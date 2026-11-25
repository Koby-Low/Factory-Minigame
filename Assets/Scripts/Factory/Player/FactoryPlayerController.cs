using UnityEngine;
using UnityEngine.InputSystem;

// Third-person movement for the factory: WASD moves relative to the camera, the character turns to face the way
// it walks. Shift runs. The mouse is free for clicking things (the camera isn't controlled by it).
[RequireComponent(typeof(Rigidbody))]
public class FactoryPlayerController : MonoBehaviour
{
    [SerializeField] private InputActionAsset actions;
    [Tooltip("Movement is relative to this camera. Defaults to the main camera.")]
    [SerializeField] private Transform cameraTransform;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float runSpeed = 9f;
    [SerializeField] private float acceleration = 30f;
    [Tooltip("Degrees per second the character turns towards where it walks.")]
    [SerializeField] private float turnSpeed = 720f;
    [SerializeField] private float animDampTime = 0.1f;

    private Rigidbody rb;
    private Animator animator;
    private InputAction move;
    private InputAction sprint;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        animator = GetComponentInChildren<Animator>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        // Nothing can push the player up (or tip them over): the height is fixed, and boxes/toys/belts don't collide with the player
        rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
        rb.useGravity = false;
        int playerLayer = FactoryLayers.Player, itemLayer = FactoryLayers.Items;
        if (playerLayer >= 0)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = playerLayer;
            if (itemLayer >= 0) Physics.IgnoreLayerCollision(playerLayer, itemLayer, true);
        }
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
    }

    void OnEnable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (actions != null)
        {
            InputActionMap map = actions.FindActionMap("Player", true);
            move = map.FindAction("Move", true);
            sprint = map.FindAction("Sprint", false);
            move.Enable();
            sprint?.Enable();
        }
    }

    void OnDisable()
    {
        move?.Disable();
        sprint?.Disable();
    }

    void FixedUpdate()
    {
        Vector2 input = move != null ? move.ReadValue<Vector2>() : Vector2.zero;
        bool running = sprint != null && sprint.IsPressed();

        // Camera-relative directions on the floor
        Vector3 forward = Vector3.forward, right = Vector3.right;
        if (cameraTransform != null)
        {
            forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
            right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
        }
        Vector3 direction = forward * input.y + right * input.x;
        if (direction.sqrMagnitude > 1f) direction.Normalize();

        Vector3 targetVelocity = direction * (running ? runSpeed : walkSpeed);
        Vector3 velocity = rb.linearVelocity;
        Vector3 horizontal = Vector3.MoveTowards(new Vector3(velocity.x, 0f, velocity.z), targetVelocity, acceleration * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);

        if (direction.sqrMagnitude > 0.01f)
        {
            Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, target, turnSpeed * Time.fixedDeltaTime));
        }
    }

    void Update()
    {
        if (animator == null) return;
        Vector3 v = rb.linearVelocity;
        animator.SetFloat(SpeedHash, new Vector3(v.x, 0f, v.z).magnitude, animDampTime, Time.deltaTime);
    }
}
