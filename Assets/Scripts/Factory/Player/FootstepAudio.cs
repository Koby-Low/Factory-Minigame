using UnityEngine;

// A footstep sound every time one of the player's feet comes down. It watches the height of both foot bones (the
// character is a humanoid): when a foot drops to the bottom of its swing while the player is moving, that's a step,
// so the steps match the walk and run animations at any speed. Each step is one of the steps cut from the walking clip.
public class FootstepAudio : MonoBehaviour
{
    [SerializeField] private AudioClip[] steps = new AudioClip[0];
    [Range(0f, 1f)] [SerializeField] private float walkVolume = 0.45f;
    [Range(0f, 1f)] [SerializeField] private float runVolume = 0.6f;
    [Tooltip("Speed (m/s) above which it counts as running (louder steps).")]
    [SerializeField] private float runSpeed = 7f;
    [Tooltip("No steps below this speed (m/s).")]
    [SerializeField] private float minSpeed = 0.5f;

    private class Foot
    {
        public Transform bone;
        public float low, high;
        public bool down = true;
    }

    private Foot left, right;
    private Rigidbody rb;
    private AudioSource source;
    private float lastStep;
    private int lastClip = -1;

    public int Steps { get; private set; }   // steps heard so far (for testing)

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;   // the player: always heard the same

        Animator animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman)
        {
            left = MakeFoot(animator.GetBoneTransform(HumanBodyBones.LeftFoot));
            right = MakeFoot(animator.GetBoneTransform(HumanBodyBones.RightFoot));
        }
    }

    private Foot MakeFoot(Transform bone)
    {
        if (bone == null) return null;
        float h = bone.position.y - transform.position.y;
        return new Foot { bone = bone, low = h, high = h };
    }

    // After the animation has moved the bones this frame
    void LateUpdate()
    {
        float speed = rb != null ? new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z).magnitude : 0f;
        Check(left, speed);
        Check(right, speed);
    }

    private void Check(Foot foot, float speed)
    {
        if (foot == null) return;
        float h = foot.bone.position.y - transform.position.y;
        float dt = Time.deltaTime;

        // The bottom and top of this foot's swing, slowly forgetting old extremes (walk and run swing differently)
        foot.low = Mathf.Min(h, foot.low + 0.1f * dt);
        foot.high = Mathf.Max(h, foot.high - 0.1f * dt);
        float range = foot.high - foot.low;
        if (range < 0.04f) { foot.down = true; return; }   // standing still: no swing

        if (!foot.down && h < foot.low + 0.2f * range)
        {
            foot.down = true;
            if (speed > minSpeed && Time.time - lastStep > 0.15f) Step(speed);
        }
        else if (foot.down && h > foot.low + 0.5f * range)
        {
            foot.down = false;   // lifted again: the next time it comes down is the next step
        }
    }

    private void Step(float speed)
    {
        if (steps.Length == 0) return;
        lastStep = Time.time;
        Steps++;
        // A different step from last time
        int i = Random.Range(0, steps.Length);
        if (steps.Length > 1 && i == lastClip) i = (i + 1) % steps.Length;
        lastClip = i;
        source.pitch = Random.Range(0.94f, 1.06f);
        source.PlayOneShot(steps[i], speed > runSpeed ? runVolume : walkVolume);
    }
}
