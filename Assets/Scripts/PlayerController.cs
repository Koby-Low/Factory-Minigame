using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    [Header("First-person camera")]
    [SerializeField] private Transform cameraTarget;        // child of the player at eye height (y ~ 1.6)
    [SerializeField] private float lookSensitivity = 0.1f;
    [SerializeField] private float minPitch = -80f;
    [SerializeField] private float maxPitch = 80f;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 2f;      // match the Walk threshold in the blend tree
    [SerializeField] private float runSpeed = 6f;       // match the Run threshold in the blend tree
    [SerializeField] private float acceleration = 15f;  // how fast you speed up / slow down
    [SerializeField] private float jumpForce = 5f;

    [Header("Animation")]
    [SerializeField] private float animDampTime = 0.1f;

    private Animator animator;
    private Rigidbody rb;
    private Vector2 moveInput;
    private Vector2 lookInput;
    private bool isSprinting;
    private bool isGrounded;

    private float yaw;    // left/right, applied to the body
    private float pitch;  // up/down, applied to the camera only

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private GameUI gameUI;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        animator = GetComponentInChildren<Animator>();
        gameUI = FindAnyObjectByType<GameUI>();

        // Smooth camera motion with a physics-driven body
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        // Physics must never tip the player over; we set the Y rotation ourselves
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        yaw = transform.eulerAngles.y;
    }

    void OnEnable()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        // Read look input every frame so the camera feels responsive
        yaw += lookInput.x * lookSensitivity;
        pitch = Mathf.Clamp(pitch - lookInput.y * lookSensitivity, minPitch, maxPitch);

        UpdateAnimator();
    }

    void LateUpdate()
    {
        // Rotate the camera target in world space every frame.
        // Its position still follows the (interpolated) body, so there is no jitter.
        if (cameraTarget != null)
        {
            cameraTarget.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }

    // Hooked up in the Player Input component (Events > Player > Move)
    public void Move(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();
    }

    // Hooked up in the Player Input component (Events > Player > Look)
    public void Look(InputAction.CallbackContext context)
    {
        lookInput = context.ReadValue<Vector2>();
        Debug.Log("Look: " + lookInput);
    }
    // Hooked up in the Player Input component (Events > Player > Sprint)
    public void Sprint(InputAction.CallbackContext context)
    {
        isSprinting = context.ReadValueAsButton();
    }

    // Hooked up in the Player Input component (Events > Player > Jump)
    public void Jump(InputAction.CallbackContext context)
    {
        if (context.performed && isGrounded)
        {
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);

            if (animator != null)
            {
                animator.SetTrigger(JumpHash);
            }
        }
    }

    public void Attack(InputAction.CallbackContext context)
    {
        if (context.performed && isGrounded && animator != null)
        {
            animator.SetTrigger(AttackHash);
        }
    }

    void FixedUpdate()
    {
        // Body faces where the player looks (left/right only)
        Quaternion bodyRotation = Quaternion.Euler(0f, yaw, 0f);
        rb.MoveRotation(bodyRotation);

        // Move relative to the look direction: W = forward, S = backward, A/D = strafe
        Vector3 movement = bodyRotation * new Vector3(moveInput.x, 0f, moveInput.y);

        // Walk or run, scaled by how far the stick is pushed (keyboard is always full)
        float inputAmount = Mathf.Clamp01(moveInput.magnitude);
        float targetSpeed = (isSprinting ? runSpeed : walkSpeed) * inputAmount;
        Vector3 targetVelocity = movement.normalized * targetSpeed;

        // Ease the horizontal velocity toward the target, keep vertical velocity for jumping/gravity
        Vector3 velocity = rb.linearVelocity;
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
        horizontal = Vector3.MoveTowards(horizontal, targetVelocity, acceleration * Time.fixedDeltaTime);

        rb.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Coin"))
        {
            Coin coin = collision.gameObject.GetComponent<Coin>();

            if (coin != null && gameUI != null)
            {
                gameUI.AddScore(coin.GetScoreValue());
                Destroy(coin.gameObject);
            }
        }
    }

    void OnCollisionStay(Collision collision)
    {
        isGrounded = true;
    }

    void OnCollisionExit(Collision collision)
    {
        isGrounded = false;
    }

    void UpdateAnimator()
    {
        if (animator == null) return;

        // Send the real horizontal speed in m/s: 0 = idle, walkSpeed = walk, runSpeed = run
        Vector3 v = rb.linearVelocity;
        float horizontalSpeed = new Vector3(v.x, 0f, v.z).magnitude;

        animator.SetFloat(SpeedHash, horizontalSpeed, animDampTime, Time.deltaTime);
    }
}