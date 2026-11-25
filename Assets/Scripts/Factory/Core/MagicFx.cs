using UnityEngine;

// Little Wonderland sparkles: a quick burst (a teacup landing on the cards, a hat popping out of the spout), a soft
// trail behind something flying, or a gentle shimmer that stays somewhere (the card slots, the teapot's spout).
// Every particle system is made in code with the one sparkle material set on the Factory object.
public class MagicFx : MonoBehaviour
{
    public static MagicFx Instance { get; private set; }

    [SerializeField] private Material sparkleMaterial;

    private static readonly Color Pink = new Color(1f, 0.55f, 0.9f);
    private static readonly Color Gold = new Color(1f, 0.85f, 0.45f);
    private static readonly Color Blue = new Color(0.6f, 0.8f, 1f);

    void Awake() => Instance = this;

    // A one-off puff of sparkles that cleans itself up
    public static void Burst(Vector3 position, int count = 14, float radius = 0.3f, float speed = 1.2f)
    {
        ParticleSystem ps = Make("Sparkle Burst", null, position, worldSpace: true);
        if (ps == null) return;
        var main = ps.main;
        main.loop = false;
        main.duration = 0.2f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.stopAction = ParticleSystemStopAction.Destroy;
        var shape = ps.shape;
        shape.radius = radius;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        ps.Play();
    }

    // A shimmer that keeps going (rate = sparkles per second). Follows its parent.
    public static ParticleSystem Shimmer(Transform parent, Vector3 localPosition, float rate, float radius)
    {
        ParticleSystem ps = Make("Sparkles", parent, Vector3.zero, worldSpace: false);
        if (ps == null) return null;
        ps.transform.localPosition = localPosition;
        var main = ps.main;
        main.loop = true;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
        var shape = ps.shape;
        shape.radius = radius;
        var emission = ps.emission;
        emission.rateOverTime = rate;
        ps.Play();
        return ps;
    }

    // Sparkles left behind in the air by something moving (rate = sparkles per second)
    public static ParticleSystem Trail(Transform parent, float rate)
    {
        ParticleSystem ps = Make("Sparkle Trail", parent, Vector3.zero, worldSpace: true);
        if (ps == null) return null;
        ps.transform.localPosition = Vector3.zero;
        var main = ps.main;
        main.loop = true;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.15f);
        var shape = ps.shape;
        shape.radius = 0.25f;
        var emission = ps.emission;
        emission.rateOverTime = rate;
        ps.Play();
        return ps;
    }

    // Stops emitting and removes the system once its last sparkle is gone (keeps them where they are)
    public static void StopAndForget(ParticleSystem ps)
    {
        if (ps == null) return;
        ps.transform.SetParent(null, true);
        var main = ps.main;
        main.stopAction = ParticleSystemStopAction.Destroy;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private static ParticleSystem Make(string name, Transform parent, Vector3 position, bool worldSpace)
    {
        if (Instance == null || Instance.sparkleMaterial == null) return null;
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        else go.transform.position = position;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);   // it starts playing as soon as it's added

        var main = ps.main;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.18f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.04f;   // drift up a little
        main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
        main.maxParticles = 200;
        var colours = new Gradient();
        colours.SetKeys(new[] { new GradientColorKey(Pink, 0f), new GradientColorKey(Gold, 0.5f), new GradientColorKey(Blue, 1f) },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(colours) { mode = ParticleSystemGradientMode.RandomColor };

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;

        // Twinkle: grow in, shrink out, fade
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var alpha = new Gradient();
        alpha.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = alpha;
        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Instance.sparkleMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }
}
