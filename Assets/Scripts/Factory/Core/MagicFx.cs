using UnityEngine;

public class MagicFx : MonoBehaviour
{
    public static MagicFx Instance { get; private set; }

    [SerializeField] private ParticleSystem burstPrefab;
    [SerializeField] private ParticleSystem shimmerPrefab;
    [SerializeField] private ParticleSystem trailPrefab;

    void Awake() => Instance = this;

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

    public static ParticleSystem Trail(Transform parent, float rate)
    {
        if (Instance == null || Instance.trailPrefab == null) return null;
        ParticleSystem ps = Instantiate(Instance.trailPrefab, parent);
        var emission = ps.emission;
        emission.rateOverTime = rate;
        return ps;
    }

    public static void StopAndForget(ParticleSystem ps)
    {
        if (ps == null) return;
        ps.transform.SetParent(null, true);
        var main = ps.main;
        main.stopAction = ParticleSystemStopAction.Destroy;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }
}
