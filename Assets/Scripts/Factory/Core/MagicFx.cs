using UnityEngine;

// Little Wonderland sparkles, made from three particle prefabs (set up in the Particle System inspector):
//  - Burst: a quick puff (a teacup landing on the cards, a hat popping out of the spout)
//  - Shimmer: a gentle sparkle that stays somewhere (the card slots, the teapot's spout)
//  - Trail: sparkles left in the air behind something flying (the boxer's teacup)
// Lives on the Factory object; the static methods can be called from anywhere.
public class MagicFx : MonoBehaviour
{
    public static MagicFx Instance { get; private set; }

    [SerializeField] private ParticleSystem burstPrefab;
    [SerializeField] private ParticleSystem shimmerPrefab;
    [SerializeField] private ParticleSystem trailPrefab;

    void Awake() => Instance = this;

    // A one-off puff of sparkles (the prefab destroys itself when it's done)
    public static void Burst(Vector3 position, int count = 14, float radius = 0.3f, float speed = 1.2f)
    {
        if (Instance == null || Instance.burstPrefab == null) return;
        ParticleSystem ps = Instantiate(Instance.burstPrefab, position, Quaternion.identity);
        var shape = ps.shape;
        shape.radius = radius;
        var main = ps.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        ps.Emit(count);
    }

    // A shimmer that keeps going (rate = sparkles per second), following its parent
    public static ParticleSystem Shimmer(Transform parent, Vector3 localPosition, float rate, float radius)
    {
        if (Instance == null || Instance.shimmerPrefab == null) return null;
        ParticleSystem ps = Instantiate(Instance.shimmerPrefab, parent);
        ps.transform.localPosition = localPosition;
        var shape = ps.shape;
        shape.radius = radius;
        var emission = ps.emission;
        emission.rateOverTime = rate;
        return ps;
    }

    // Sparkles left behind by something moving (rate = sparkles per second)
    public static ParticleSystem Trail(Transform parent, float rate)
    {
        if (Instance == null || Instance.trailPrefab == null) return null;
        ParticleSystem ps = Instantiate(Instance.trailPrefab, parent);
        var emission = ps.emission;
        emission.rateOverTime = rate;
        return ps;
    }

    // Stops a shimmer or trail; its last sparkles fade where they are, then it's removed
    public static void StopAndForget(ParticleSystem ps)
    {
        if (ps == null) return;
        ps.transform.SetParent(null, true);
        var main = ps.main;
        main.stopAction = ParticleSystemStopAction.Destroy;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }
}
