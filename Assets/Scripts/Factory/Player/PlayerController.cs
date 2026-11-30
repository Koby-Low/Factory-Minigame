using UnityEngine;
using UnityEngine.InputSystem;

// Third-person movement (based on the course's PlayerController). WASD moves relative to the camera and the
// character turns to face the way it walks; Shift runs; Space jumps (over the belts, for example).
// Move, Sprint and Jump are called by the Player Input component (Events > Player).
// It also drives the Animator: Speed (idle / walk / run blend tree), and the Jump, Grab and Build triggers.
[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float runSpeed = 9f;
    [Tooltip("How fast you speed up and slow down.")]
    [SerializeField] private float acceleration = 30f;
    [SerializeField] private float turnSpeed = 720f;
    [Tooltip("Upward speed when jumping (m/s). 5.5 clears a conveyor belt.")]
    [SerializeField] private float jumpSpeed = 5.5f;

    [Header("Animation")]
    [SerializeField] private float animDampTime = 0.1f;

    private Rigidbody rb;
    private Animator animator;
    private Vector2 moveInput;
    private bool isSprinting;
    private bool isGrounded;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int GrabHash = Animator.StringToHash("Grab");
    private static readonly int BuildHash = Animator.StringToHash("Build");

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        animator = GetComponentInChildren<Animator>();
        rb.constraints = RigidbodyConstraints.FreezeRotation;   // it can't tip over
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;

        // Cups, toys and belts (the Items layer) don't push the player around
        int playerLayer = FactoryLayers.Player, itemLayer = FactoryLayers.Items;
        if (playerLayer >= 0)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = playerLayer;
            if (itemLayer >= 0) Physics.IgnoreLayerCollision(playerLayer, itemLayer, true);
        }
    }

    // ---------- Input (Player Input component events) ----------

    public void Move(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();
    }

    public void Sprint(InputAction.CallbackContext context)
    {
        isSprinting = context.ReadValueAsButton();   // true while held
    }

    public void Jump(InputAction.CallbackContext context)
    {
        if (!context.performed || !isGrounded) return;
        rb.AddForce(Vector3.up * jumpSpeed, ForceMode.VelocityChange);
        isGrounded = false;
        if (animator != null) animator.SetTrigger(JumpHash);
    }

    // ---------- Animations started by other scripts ----------

    public void PlayGrab()
    {
        if (animator != null) animator.SetTrigger(GrabHash);
    }

    public void PlayBuild()
    {
        if (animator != null) animator.SetTrigger(BuildHash);
    }

    // ---------- Moving ----------

    void FixedUpdate()
    {
        // Camera-relative directions on the floor
        Vector3 forward = cameraTransform.forward;
        Vector3 right = cameraTransform.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();
        Vector3 movement = forward * moveInput.y + right * moveInput.x;
        if (movement.sqrMagnitude > 1f) movement.Normalize();

        // Ease the horizontal velocity towards the target; keep the vertical velocity for jumping and gravity
        Vector3 target = movement * (isSprinting ? runSpeed : walkSpeed);
        Vector3 velocity = rb.linearVelocity;
        Vector3 horizontal = Vector3.MoveTowards(new Vector3(velocity.x, 0f, velocity.z), target, acceleration * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);

        if (movement.sqrMagnitude > 0.01f)
        {
            Quaternion turned = Quaternion.LookRotation(movement, Vector3.up);
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, turned, turnSpeed * Time.fixedDeltaTime));
        }
    }

    void Update()
    {
        if (animator == null) return;
        Vector3 v = rb.linearVelocity;
        animator.SetFloat(SpeedHash, new Vector3(v.x, 0f, v.z).magnitude, animDampTime, Time.deltaTime);
    }

    // Standing on something (the floor, or the top of a belt after a jump): touching it from above, not a wall
    void OnCollisionStay(Collision collision)
    {
        foreach (ContactPoint contact in collision.contacts)
            if (contact.normal.y > 0.5f) isGrounded = true;
    }

    void OnCollisionExit(Collision collision)
    {
        isGrounded = false;
    }
}
