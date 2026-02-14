using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.InputSystem;

public class BallThrower : MonoBehaviour
{
    public enum PlayerThrowState
    {
        NoBall,
        HasBall
    }

    [Header("Carry Settings")]
    [SerializeField] GameObject throwPoint;
    [SerializeField] Vector3 carryOffset = new Vector3(0f, 1.2f, 1f);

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

    void OnEnable()
    {
        input.Player.Enable();
        input.Player.Throw.performed += _ => TryThrow();
    }

    void OnDisable()
    {
        input.Player.Throw.performed -= _ => TryThrow();
        input.Player.Disable();
    }

    void Start()
    {
        if (throwPoint != null)
            carryOffset = throwPoint.transform.localPosition;
    }

    void Update()
    {
        if (ballCarryRig != null)
        {
            ballCarryRig.weight = Mathf.MoveTowards(
                ballCarryRig.weight,
                ikTarget,
                Time.deltaTime * ikBlendSpeed);
        }

        if (heldBall != null)
        {
            Vector3 targetPos = transform.TransformPoint(carryOffset);
            heldBall.transform.position = targetPos;
        }

        if (currentState == PlayerThrowState.HasBall)
        {
            meterValue = Mathf.PingPong(Time.time * meterSpeed, 1f);
            throwPower = Mathf.Lerp(minThrowForce, maxThrowForce, meterValue);
        }
    }

    void TryThrow()
    {
        if (currentState == PlayerThrowState.HasBall)
            ThrowBall();
    }

    void OnCollisionEnter(Collision other)
    {
        if (currentState != PlayerThrowState.NoBall)
            return;

        if (other.gameObject.CompareTag("Ball"))
            PickupBall(other.gameObject);
    }

    void PickupBall(GameObject ball)
    {
        heldBall = ball;

        Rigidbody rb = heldBall.GetComponent<Rigidbody>();
        Collider col = heldBall.GetComponent<Collider>();

        rb.isKinematic = true;
        rb.detectCollisions = false;
        col.enabled = false;

        heldBall.transform.SetParent(transform);
        heldBall.transform.localPosition = carryOffset;
        heldBall.transform.localRotation = Quaternion.identity;

        ikTarget = 1f;
        currentState = PlayerThrowState.HasBall;

        //Debug.Log("Ball picked up");
    }

    void ThrowBall()
    {
        Debug.Log("Attempting to throw ball...");
        if (heldBall == null)
            return;

        Rigidbody rb = heldBall.GetComponent<Rigidbody>();
        Collider col = heldBall.GetComponent<Collider>();

        heldBall.transform.SetParent(null);

        rb.isKinematic = false;
        rb.detectCollisions = true;
        col.enabled = true;

        rb.linearVelocity = Vector3.zero;

        Vector3 dir = throwPoint != null ? throwPoint.transform.forward : transform.forward;

        rb.AddForce(dir * throwPower, ForceMode.Impulse);

        ikTarget = 0f;
        heldBall = null;
        currentState = PlayerThrowState.NoBall;

        //Debug.Log($"Ball thrown with power: {throwPower}");
    }

    public float GetMeterValue()
    {
        return meterValue;
    }
}
