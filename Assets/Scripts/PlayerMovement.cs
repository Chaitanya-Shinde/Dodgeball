using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.InputSystem;
using Unity.Netcode;

public class PlayerMovement : NetworkBehaviour
{
    [SerializeField] float moveSpeed = 6f;
    [SerializeField] float dodgeDistance = 3f;
    [SerializeField] float jumpForce = 6f;

    //[SerializeField] Transform playerRotation;

    [SerializeField] bool lockCursor = true;


    [Header("Fall Settings")]
    [SerializeField] float fallMultiplier = 2.5f;
    [SerializeField] float maxFallSpeed = -25f;


    [Header("Ground Check")]
    [SerializeField] Transform groundCheck;
    [SerializeField] float groundRadius = 0.25f;
    [SerializeField] LayerMask groundLayer;

    bool isGrounded;
    float verticalVelocity;


    [Header("Animation")]
    [SerializeField] float animSmoothTime = 0.1f;
    [SerializeField] Rig headLookRig;
    [SerializeField] float headRigBlendSpeed = 6f;
    float headRigTarget;

    PlayerInputActions input;
    Rigidbody rb;
    Animator animator;

    Vector2 moveInput;

    float currentSpeed;
    float currentHorizontal;

    [SerializeField] Transform cameraTransform;
    [SerializeField] Camera playerCamera;
    [SerializeField] GameObject cinemachineCam;




    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        input = new PlayerInputActions();

        animator = GetComponentInChildren<Animator>();

        // AUTO FIND CAMERA
        if (cameraTransform == null)
            cameraTransform = Camera.main.transform;
    }

    void OnEnable()
    {
        if (lockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }


        input.Player.Enable();

        input.Player.Move.performed += ctx => moveInput = ctx.ReadValue<Vector2>();
        input.Player.Move.canceled += _ => moveInput = Vector2.zero;

        input.Player.Dodge.performed += _ => Dodge();
        input.Player.Jump.performed += _ => Jump();
    }

    void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;


        moveInput = Vector2.zero;

        input.Player.Move.performed -= ctx => moveInput = ctx.ReadValue<Vector2>();
        input.Player.Move.canceled -= _ => moveInput = Vector2.zero;

        input.Player.Dodge.performed -= _ => Dodge();
        input.Player.Jump.performed -= _ => Jump();

        input.Player.Disable();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsOwner)
        {
              

            // Disable camera for non-owners
            if (playerCamera != null)
                playerCamera.enabled = false;

            if (cinemachineCam != null)
                // kill cinemachine
                cinemachineCam.SetActive(false);

            // kill audio
            AudioListener listener = playerCamera.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = false;

            rb.isKinematic = true; //disabling physics for non owners, since we will just be updating their position via network
            enabled = false;
        }
    }


    void Update()
    {
        if (!IsOwner) return;


        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (Mouse.current.leftButton.wasPressedThisFrame &&
        Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Head tracking only when grounded
        headRigTarget = isGrounded ? 1f : 0f;

        if (headLookRig != null)
        {
            headLookRig.weight = Mathf.MoveTowards(
                headLookRig.weight,
                headRigTarget,
                Time.deltaTime * headRigBlendSpeed);
        }


        verticalVelocity = rb.linearVelocity.y;

        animator.SetFloat("vertical", verticalVelocity);
        animator.SetBool("grounded", isGrounded);

    }



    void FixedUpdate()
    {

        if (!IsOwner) return;


        if (!Application.isFocused)
        {
            moveInput = Vector2.zero;
        }




        isGrounded = Physics.CheckSphere(
            groundCheck.position,
            groundRadius,
            groundLayer);

        

        

        


        // Deadzone
        if (moveInput.sqrMagnitude < 0.05f)
            moveInput = Vector2.zero;

        //Vector3 forward = transform.forward;
        //Vector3 right = transform.right;


        //forward.y = 0;
        //right.y = 0;

        //Vector3 moveDir = forward * moveInput.y + right * moveInput.x;

        Vector3 camForward = cameraTransform.forward;
        Vector3 camRight = cameraTransform.right;

        camForward.y = 0;
        camRight.y = 0;

        camForward.Normalize();
        camRight.Normalize();

        Vector3 moveDir = camForward * moveInput.y + camRight * moveInput.x;

        if (moveDir.sqrMagnitude > 0.05f)
        {
            Quaternion targetRot = Quaternion.LookRotation(moveDir);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRot,
                12f * Time.deltaTime

            );
            rb.MovePosition(rb.position + moveDir.normalized * moveSpeed * Time.deltaTime);
        }


        //// Move
        //if (moveDir != Vector3.zero)
        //{
        //    //transform.position += moveDir.normalized * moveSpeed * Time.deltaTime;
            

        //}

        UpdateAnimator(moveInput);

        ApplyBetterFall();

    }

    void ApplyBetterFall()
    {
        if (!isGrounded && rb.linearVelocity.y < 0f)
        {
            // Extra downward acceleration ONLY on Y
            float extraGravity = Physics.gravity.y * (fallMultiplier - 1f);

            rb.AddForce(Vector3.up * extraGravity, ForceMode.Acceleration);

            // Clamp ONLY Y velocity
            Vector3 vel = rb.linearVelocity;

            if (vel.y < maxFallSpeed)
            {
                vel.y = maxFallSpeed;
                rb.linearVelocity = vel;
            }
        }
    }


    void UpdateAnimator(Vector2 inputDir)
    {
        float targetSpeed = inputDir.magnitude;
        float targetHorizontal = inputDir.x;

        // HARD DEADZONE
        if (targetSpeed < 0.05f)
        {
            targetSpeed = 0f;
            targetHorizontal = 0f;
        }

        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, Time.deltaTime / animSmoothTime);
        currentHorizontal = Mathf.MoveTowards(currentHorizontal, targetHorizontal, Time.deltaTime / animSmoothTime);

        animator.SetFloat("speed", currentSpeed);
        animator.SetFloat("horizontal", currentHorizontal);
    }



    void Dodge()
    {
        transform.position += transform.forward * dodgeDistance;
    }

    void Jump()
    {
        if (!isGrounded) return;

        // Reset vertical velocity before jump
        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

        rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);

       
    }


    void OnDrawGizmosSelected()
    {
        if (!groundCheck) return;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(groundCheck.position, groundRadius);
    }

}
