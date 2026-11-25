using UnityEngine;

// Put this on the Player (same object as PlayerController).
// Every frame, after the Animator has posed the character, it moves the
// CameraTarget to the head bone, so the camera follows walking, crouching,
// attacking and other animations. Rotation is still controlled by the mouse
// in PlayerController, so animations never jerk the view around.
[DefaultExecutionOrder(-50)] // run before the Cinemachine Brain updates the camera
public class FirstPersonHeadFollow : MonoBehaviour
{
    [SerializeField] private Transform cameraTarget;   // child of the Player, NOT of the head bone
    [SerializeField] private Transform headBone;       // the character's head bone

    [Header("Placement")]
    [Tooltip("How far in front of the head bone the camera sits (metres, along the body's forward).")]
    [SerializeField] private float forwardOffset = 0.12f;
    [Tooltip("Extra height above the head bone's pivot, to put the camera at eye level.")]
    [SerializeField] private float heightOffset = 0.08f;

    [Header("Feel")]
    [Tooltip("1 = follow the head fully, 0 = stay at a fixed eye height. Around 0.6 keeps motion but reduces bobbing.")]
    [Range(0f, 1f)]
    [SerializeField] private float followAmount = 0.7f;
    [Tooltip("Higher = snappier, lower = smoother. 0 disables smoothing.")]
    [SerializeField] private float smoothing = 20f;

    private Vector3 restLocalPosition;

    void Awake()
    {
        if (headBone == null)
        {
            Animator animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            }
        }

        if (cameraTarget == null || headBone == null)
        {
            Debug.LogWarning("FirstPersonHeadFollow: assign the Camera Target and Head Bone.", this);
            enabled = false;
            return;
        }

        // The CameraTarget's starting spot is the fixed eye position used when followAmount < 1
        restLocalPosition = cameraTarget.localPosition;
    }

    void LateUpdate()
    {
        // Where the head is this frame, converted to the player's local space
        Vector3 headWorld = headBone.position
                            + transform.forward * forwardOffset
                            + Vector3.up * heightOffset;
        Vector3 headLocal = transform.InverseTransformPoint(headWorld);

        // Blend between a fixed eye position and the animated head position
        Vector3 targetLocal = Vector3.Lerp(restLocalPosition, headLocal, followAmount);

        if (smoothing > 0f)
        {
            float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            cameraTarget.localPosition = Vector3.Lerp(cameraTarget.localPosition, targetLocal, t);
        }
        else
        {
            cameraTarget.localPosition = targetLocal;
        }
    }
}
