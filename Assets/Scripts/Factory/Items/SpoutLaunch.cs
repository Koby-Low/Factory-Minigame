using System;
using System.Collections;
using UnityEngine;

// A toy coming out of the teapot's spout. It slides out of the spout small, then grows to its full size while it
// flies: either on its own with physics to a landing spot (the bin), or along an arc into a teacup (the automatic
// boxer), after which the boxer takes it. Physics and colliders are off until it's out of the spout.
public class SpoutLaunch : MonoBehaviour
{
    private const float EmergeTime = 0.5f;
    private const float StartScale = 0.12f;   // inside the spout
    private const float OutScale = 0.3f;      // at the tip, before it grows
    private const float GrowTime = 0.4f;

    private Transform spout;
    private float tempo = 1f;   // < 1 plays it faster (an upgraded teapot)
    private Vector3 fullScale;
    private Rigidbody[] bodies;
    private Collider[] colliders;

    // Out of the spout, then falls by itself so it lands at landAt
    public static void ToLanding(GameObject toy, Transform spout, Vector3 landAt, float tempo = 1f)
    {
        var launch = Begin(toy, spout, tempo);
        launch.StartCoroutine(launch.RunToLanding(landAt));
    }

    // Out of the spout, then along an arc into target() (followed every frame, in case it moves). onArrive gets the
    // toy at full size, still without physics.
    public static void IntoTarget(GameObject toy, Transform spout, Func<Vector3> target, Action<GameObject> onArrive, float tempo = 1f)
    {
        var launch = Begin(toy, spout, tempo);
        launch.StartCoroutine(launch.RunIntoTarget(target, onArrive));
    }

    private static SpoutLaunch Begin(GameObject toy, Transform spout, float tempo)
    {
        var launch = toy.AddComponent<SpoutLaunch>();
        launch.spout = spout;
        launch.tempo = Mathf.Max(0.05f, tempo);
        launch.fullScale = toy.transform.localScale;
        launch.bodies = toy.GetComponentsInChildren<Rigidbody>();
        launch.colliders = toy.GetComponentsInChildren<Collider>();
        launch.SetPhysics(false);
        toy.transform.localScale = launch.fullScale * StartScale;
        launch.PlaceInSpout(0f);
        return launch;
    }

    private void SetPhysics(bool on)
    {
        foreach (Rigidbody rb in bodies) if (rb != null) rb.isKinematic = !on;
        foreach (Collider c in colliders) if (c != null) c.enabled = on;
    }

    // t 0..1: from inside the spout to just past its tip
    private void PlaceInSpout(float t)
    {
        Vector3 from = spout.position - spout.forward * 0.45f;
        Vector3 to = spout.position + spout.forward * 0.15f;
        Vector3 flat = Vector3.ProjectOnPlane(spout.forward, Vector3.up);
        transform.SetPositionAndRotation(Vector3.Lerp(from, to, t),
            Quaternion.LookRotation(flat.sqrMagnitude > 1e-4f ? flat : Vector3.forward, Vector3.up) * Quaternion.Euler(-25f, 0f, 0f));
        transform.localScale = fullScale * Mathf.Lerp(StartScale, OutScale, t);
    }

    private IEnumerator Emerge()
    {
        float emerge = EmergeTime * tempo;
        for (float time = 0f; time < emerge; time += Time.deltaTime)
        {
            if (spout == null) yield break;
            float t = time / emerge;
            PlaceInSpout(t * t * (3f - 2f * t));
            yield return null;
        }
        if (spout != null) PlaceInSpout(1f);
        MagicFx.Burst(transform.position, 10, 0.2f, 0.8f);
    }

    private IEnumerator RunToLanding(Vector3 landAt)
    {
        yield return Emerge();

        // Throw it so it lands at landAt after a short flight
        float flight = 0.75f * tempo;
        Vector3 start = transform.position;
        Vector3 velocity = (landAt - start - 0.5f * Physics.gravity * flight * flight) / flight;
        SetPhysics(true);
        foreach (Rigidbody rb in bodies)
        {
            if (rb == null) continue;
            rb.linearVelocity = velocity;
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 2f;
        }

        // Grow to full size in the air
        float grow = GrowTime * tempo;
        for (float time = 0f; time < grow; time += Time.deltaTime)
        {
            float t = time / grow;
            transform.localScale = fullScale * Mathf.Lerp(OutScale, 1f, t * t * (3f - 2f * t));
            yield return null;
        }
        transform.localScale = fullScale;
        Destroy(this);
    }

    private IEnumerator RunIntoTarget(Func<Vector3> target, Action<GameObject> onArrive)
    {
        yield return Emerge();

        float flight = 0.55f * tempo;
        Vector3 start = transform.position;
        Quaternion startRotation = transform.rotation;
        Quaternion upright = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized, Vector3.up);
        for (float time = 0f; time < flight; time += Time.deltaTime)
        {
            float t = time / flight;
            Vector3 end = target();
            Vector3 p = Vector3.Lerp(start, end, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.6f);
            transform.SetPositionAndRotation(p, Quaternion.Slerp(startRotation, upright, t));
            transform.localScale = fullScale * Mathf.Lerp(OutScale, 1f, Mathf.Clamp01(t / 0.7f));
            yield return null;
        }
        transform.SetPositionAndRotation(target(), upright);
        transform.localScale = fullScale;
        Destroy(this);
        onArrive?.Invoke(gameObject);
    }

    // Stops the launch early and restores full size and physics (e.g. if picked up or caught mid-flight)
    public void CancelAndRestoreScale()
    {
        StopAllCoroutines();
        transform.localScale = fullScale;
        SetPhysics(true);
        Destroy(this);
    }
}
