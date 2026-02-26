using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.InputSystem;

public class BallThrower : NetworkBehaviour
{
    public enum PlayerThrowState
    {
        NoBall,
        HasBall
    }

    [Header("Carry Settings")]
    [SerializeField] Transform throwPoint;
    [SerializeField] Vector3 carryOffset;

    [Header("Throw Power")]
    [SerializeField] float meterSpeed = 2f;
    [SerializeField] float minThrowForce = 6f;
    [SerializeField] float maxThrowForce = 20f;

    [Header("IK")]
    [SerializeField] Rig ballCarryRig;
    [SerializeField] float ikBlendSpeed = 6f;

    [SerializeField]PlayerThrowState currentState = PlayerThrowState.NoBall;

    GameObject heldBall;
    float ikTarget;

    float meterValue;
    float throwPower;

    PlayerInputActions input;

    void Awake()
    {
        input = new PlayerInputActions();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsOwner) return;

        input.Enable();
        input.Player.Throw.performed += OnThrow;
    }

    public override void OnNetworkDespawn()
    {
        if (!IsOwner) return;

        input.Player.Throw.performed -= OnThrow;
        input.Disable();
    }

    void OnThrow(InputAction.CallbackContext ctx)
    {
        if (currentState == PlayerThrowState.HasBall)
        {
            RequestThrowServerRpc(throwPoint.forward, throwPower);
        }
    }

    void Update()
    {
        // IK blend (local visual only)
        if (ballCarryRig != null)
        {
            ballCarryRig.weight = Mathf.MoveTowards(
                ballCarryRig.weight,
                ikTarget,
                Time.deltaTime * ikBlendSpeed);
        }

        // Local visual carry alignment
        if (heldBall != null)
        {
            Vector3 targetPos = transform.TransformPoint(carryOffset);
            heldBall.transform.position = targetPos;
        }

        // Throw meter (owner only)
        if (IsOwner && currentState == PlayerThrowState.HasBall)
        {
            meterValue = Mathf.PingPong(Time.time * meterSpeed, 1f);
            throwPower = Mathf.Lerp(minThrowForce, maxThrowForce, meterValue);
        }
    }

    void OnCollisionEnter(Collision other)
    {
        if (!IsOwner) return;

        if (currentState != PlayerThrowState.NoBall)
            return;

        if (other.gameObject.CompareTag("Ball"))
        {
            NetworkObject netObj = other.gameObject.GetComponent<NetworkObject>();
            if (netObj != null)
            {
                RequestPickupServerRpc(netObj);
            }
        }
    }

    // ================= SERVER AUTHORITY =================

    [ServerRpc]
    void RequestPickupServerRpc(NetworkObjectReference ballRef)
    {
        if (!ballRef.TryGet(out NetworkObject ballNet)) return;

        PickupBallServer(ballNet.gameObject);
    }

    void PickupBallServer(GameObject ball)
    {

        Rigidbody rb = ball.GetComponent<Rigidbody>();
        Collider col = ball.GetComponent<Collider>();

        rb.isKinematic = true;
        rb.detectCollisions = false;
        col.enabled = false;

        ball.transform.SetParent(transform);
        ball.transform.localPosition = carryOffset;
        ball.transform.localRotation = Quaternion.identity;

        var netTrans = ball.GetComponent<NetworkTransform>();
        Debug.Log(netTrans.name);
        if (netTrans != null)
        {
            Debug.Log("we have the ball");
            netTrans.enabled = false; // Stop network syncing
        }        

        // Tell everyone visually
        SetPickupClientRpc(ball.GetComponent<NetworkObject>());

        heldBall = ball;
        currentState = PlayerThrowState.HasBall;
        ikTarget = 1f;
    }

    //[ClientRpc]
    //void SetPickupClientRpc(NetworkObjectReference ballRef)
    //{
    //    if (!ballRef.TryGet(out NetworkObject netBall)) return;

    //    heldBall = netBall.gameObject;
    //    currentState = PlayerThrowState.HasBall;
    //    ikTarget = 1f;


    //    // Parent the ball locally on the client
    //    heldBall.transform.SetParent(transform);
    //    heldBall.transform.localPosition = carryOffset;
    //    heldBall.transform.localRotation = Quaternion.identity;

    //    // --- ADD THIS TO FIX THE OFFSET ON CLIENTS ---
    //    // Disable physics locally so it doesn't fight the transform
    //    Rigidbody rb = heldBall.GetComponent<Rigidbody>();
    //    if (rb != null) rb.isKinematic = true;
    //}

    [ClientRpc]
    void SetPickupClientRpc(NetworkObjectReference ballRef)
    {
        if (!ballRef.TryGet(out NetworkObject netBall)) return;

        heldBall = netBall.gameObject;
        currentState = PlayerThrowState.HasBall;
        ikTarget = 1f;

        // 1. Force Kinematic on Client so local physics don't "drag" the ball
        Rigidbody rb = heldBall.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        // 2. Force Parenting
        heldBall.transform.SetParent(transform);

        // 3. Force Local Position (Crucial: Use localPosition, not position)
        heldBall.transform.localPosition = carryOffset;
        heldBall.transform.localRotation = Quaternion.identity;

        var netTrans = heldBall.GetComponent<NetworkTransform>();
        Debug.Log(netTrans.name);
        if (netTrans != null)
        {
            Debug.Log("we have the ball");
            netTrans.enabled = false; // Stop network syncing
        }
    }

    [ServerRpc]
    void RequestThrowServerRpc(Vector3 dir, float power)
    {
        ThrowBallServer(dir, power);
    }

    void ThrowBallServer(Vector3 dir, float power)
    {
        if (heldBall == null) return;

        var netTrans = heldBall.GetComponent<NetworkTransform>();
        if (netTrans != null) netTrans.enabled = true; // Resume network syncing

        Rigidbody rb = heldBall.GetComponent<Rigidbody>();
        Collider col = heldBall.GetComponent<Collider>();
        Collider playerCol = GetComponent<Collider>();

        heldBall.transform.SetParent(null);
        heldBall.transform.position = throwPoint.position + dir * 0.5f;

        rb.isKinematic = false;
        rb.detectCollisions = true;
        col.enabled = true;

        Physics.IgnoreCollision(col, playerCol, true);

        rb.linearVelocity = Vector3.zero;
        rb.AddForce(dir * power, ForceMode.Impulse);

        SetThrowClientRpc();

        heldBall = null;
        currentState = PlayerThrowState.NoBall;
        ikTarget = 0f;
    }

    [ClientRpc]
    void SetThrowClientRpc()
    {
        if (heldBall != null)
        {
            heldBall.transform.SetParent(null);

            var netTrans = heldBall.GetComponent<NetworkTransform>();
            Debug.Log(netTrans.name);
            if (netTrans != null)
            {
                Debug.Log("we have the ball");
                netTrans.enabled = true; // Stop network syncing
            }

            // Re-enable physics locally so NetworkTransform can take over smoothly
            Rigidbody rb = heldBall.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = false;

        }

        heldBall = null;
        currentState = PlayerThrowState.NoBall;
        ikTarget = 0f;
    }

    public float GetMeterValue()
    {
        return meterValue;
    }
}
