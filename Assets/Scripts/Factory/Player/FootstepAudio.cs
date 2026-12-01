using UnityEngine;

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

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;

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

        foot.low = Mathf.Min(h, foot.low + 0.1f * dt);
        foot.high = Mathf.Max(h, foot.high - 0.1f * dt);
        float range = foot.high - foot.low;
        if (range < 0.04f) { foot.down = true; return; }

        if (!foot.down && h < foot.low + 0.2f * range)
        {
            foot.down = true;
            if (speed > minSpeed && Time.time - lastStep > 0.15f) Step(speed);
        }
        else if (foot.down && h > foot.low + 0.5f * range)
        {
            foot.down = false;
        }
    }

    private void Step(float speed)
    {
        if (steps.Length == 0) return;
        lastStep = Time.time;
        int i = Random.Range(0, steps.Length);
        if (steps.Length > 1 && i == lastClip) i = (i + 1) % steps.Length;
        lastClip = i;
        source.pitch = Random.Range(0.94f, 1.06f);
        source.PlayOneShot(steps[i], speed > runSpeed ? runVolume : walkVolume);
    }
}
