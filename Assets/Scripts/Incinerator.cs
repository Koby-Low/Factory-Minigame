using System.Collections.Generic;
using UnityEngine;

// Put this on the incinerator (an object with a Box Collider).
// - Toys and boxes that land on, are thrown onto, or hit the incinerator burst into a cloud of
//   particles in their own colour (a full box mixes in the colours
//   of the toys inside). The object is removed, the particles fade out, and that's it.
// - A looping fire effect is placed on top and stretched to fit the incinerator,
//   so every incinerator with this script gets its own fire.
public class Incinerator : MonoBehaviour
{
    [Header("What burns")]
    [Tooltip("Objects with one of these tags (on the object or one of its parents) are burned. Tags are case-sensitive.")]
    [SerializeField] private string[] burnableTags = { "Toy", "Box" };

    [Header("Burn zone (on top of the incinerator)")]
    [Tooltip("How far above the top surface things get burned.")]
    [SerializeField] private float zoneHeight = 0.6f;
    [Tooltip("Shrinks the zone from the edges (metres), so things only brushing the side don't burn.")]
    [SerializeField] private float edgeInset = 0.05f;
    [SerializeField] private LayerMask burnMask = ~0;

    [Header("Hitting the sides")]
    [Tooltip("Also burn toys that hit the sides of the incinerator, not only ones that land on top. Makes throwing much more forgiving.")]
    [SerializeField] private bool burnOnSideHit = true;
    [Tooltip("How close (metres) a toy has to get to the sides to count as a hit.")]
    [SerializeField] private float sideMargin = 0.15f;

    [Header("Burn effect")]
    [Tooltip("One-shot particle burst. Its colour and shape are set to match the burned object.")]
    [SerializeField] private ParticleSystem burnEffectPrefab;
    [Tooltip("Particles per metre of object size (bigger toys = more particles).")]
    [SerializeField] private float particlesPerMetre = 900f;
    [SerializeField] private int minParticles = 150;
    [SerializeField] private int maxParticles = 1500;
    [Tooltip("How much darker / lighter the particles can be than the object's colour, for some variation.")]
    [Range(0f, 1f)] [SerializeField] private float colourVariation = 0.35f;

    [Header("Fire on top")]
    [Tooltip("Looping fire effect. Every Particle System in it with a Box shape is stretched over the top of the incinerator.")]
    [SerializeField] private GameObject fireEffectPrefab;

    // Objects already burning, so they are only burned once
    private readonly HashSet<GameObject> burned = new HashSet<GameObject>();
    private readonly Collider[] hits = new Collider[64];


    void Start()
    {
        SpawnFire();
    }

    void FixedUpdate()
    {
        GetTop(out Vector3 topCentre, out Vector2 topSize, out Quaternion rotation);

        Vector3 up = rotation * Vector3.up;
        Vector3 zoneCentre = topCentre + up * (zoneHeight * 0.5f);
        Vector3 halfExtents = new Vector3(
            Mathf.Max(0.01f, topSize.x * 0.5f - edgeInset),
            zoneHeight * 0.5f,
            Mathf.Max(0.01f, topSize.y * 0.5f - edgeInset));

        BurnOverlapping(zoneCentre, halfExtents, rotation);

        // The whole incinerator, a little bigger, so toys that hit a side burn too
        BoxCollider box = GetComponent<BoxCollider>();
        if (burnOnSideHit && box != null)
        {
            Vector3 bodyHalf = Vector3.Scale(box.size, transform.lossyScale) * 0.5f;
            bodyHalf = new Vector3(Mathf.Abs(bodyHalf.x), Mathf.Abs(bodyHalf.y), Mathf.Abs(bodyHalf.z)) + Vector3.one * sideMargin;
            BurnOverlapping(transform.TransformPoint(box.center), bodyHalf, transform.rotation);
        }

        // Forget objects that are gone
        burned.RemoveWhere(go => go == null);
    }

    private void BurnOverlapping(Vector3 centre, Vector3 halfExtents, Quaternion rotation)
    {
        int count = Physics.OverlapBoxNonAlloc(centre, halfExtents, hits, rotation, burnMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            GameObject burnable = FindBurnableRoot(hits[i].transform);
            if (burnable != null && burned.Add(burnable))
            {
                Burn(burnable);
            }
        }
    }

    private GameObject FindBurnableRoot(Transform t)
    {
        while (t != null)
        {
            foreach (string tag in burnableTags)
            {
                if (t.CompareTag(tag))
                    return t.gameObject;
            }
            t = t.parent;
        }
        return null;
    }

    // Replace the object with particles in its colour, then remove it.
    // A box burns in its own colour mixed with the colours of the toys inside it.
    public void Burn(GameObject obj)
    {
        if (burnEffectPrefab != null)
        {
            List<Renderer> renderers = ObjectColour.GetRenderers(obj);

            if (renderers.Count > 0)
            {
                List<Color> palette = new List<Color> { ObjectColour.Of(renderers) };

                Box box = obj.GetComponent<Box>();
                if (box != null)
                {
                    palette.AddRange(box.ContentsColours);
                }

                // Bigger objects get more particles, shared between their renderers
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
                int total = Mathf.Clamp(Mathf.RoundToInt(bounds.size.magnitude * particlesPerMetre), minParticles, maxParticles);

                foreach (Renderer r in renderers)
                {
                    SpawnBurnEffect(r, palette, Mathf.Max(1, total / renderers.Count));
                }
            }
        }

        Destroy(obj);
    }

    private void SpawnBurnEffect(Renderer renderer, List<Color> palette, int particleCount)
    {
        Transform rt = renderer.transform;
        ParticleSystem fx = Instantiate(burnEffectPrefab, rt.position, rt.rotation);

        // Emit from the object's surface, so the particles take its shape
        Mesh emitMesh = null;

        if (renderer is SkinnedMeshRenderer skinned)
        {
            // Snapshot of the current (ragdoll) pose. The ragdoll's bones move, but the renderer's
            // own transform stays where the toy was spawned (e.g. the chute), so convert the
            // snapshot to world space and put the effect where the toy actually is.
            emitMesh = new Mesh();
            skinned.BakeMesh(emitMesh, true);

            Vector3[] vertices = emitMesh.vertices;
            Bounds worldBounds = new Bounds(rt.TransformPoint(vertices[0]), Vector3.zero);
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = rt.TransformPoint(vertices[i]);
                worldBounds.Encapsulate(vertices[i]);
            }
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] -= worldBounds.center;   // relative to the effect's position
            }
            emitMesh.vertices = vertices;
            emitMesh.RecalculateNormals();
            emitMesh.RecalculateBounds();

            fx.transform.SetPositionAndRotation(worldBounds.center, Quaternion.identity);
            Destroy(emitMesh, fx.main.duration + fx.main.startLifetime.constantMax + 1f);
        }
        else
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null && filter.sharedMesh.isReadable)
            {
                emitMesh = filter.sharedMesh;
                fx.transform.localScale = rt.lossyScale;
            }
        }

        if (emitMesh == null)
        {
            // Mesh can't be read: fall back to a box the size of the object
            fx.transform.SetPositionAndRotation(renderer.bounds.center, Quaternion.identity);
        }

        // The root system gets the object's colour. Child systems (flash, sparks) keep their
        // own colours and particle counts, but also emit from the object's shape.
        foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.ShapeModule shape = ps.shape;
            if (emitMesh != null)
            {
                shape.shapeType = ParticleSystemShapeType.Mesh;
                shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
                shape.mesh = emitMesh;
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = renderer.bounds.size;
            }

            ParticleSystem.MainModule main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Shape;   // scale the shape, not the particle size
        }

        ParticleSystem.MainModule rootMain = fx.main;
        rootMain.startColor = MakeStartColour(palette);

        ParticleSystem.EmissionModule emission = fx.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)particleCount) });

        fx.Play(true);
    }

    // One colour: each particle gets a random shade of it.
    // Several colours (box + contents): each particle randomly gets one of them, in a darker or lighter shade.
    private ParticleSystem.MinMaxGradient MakeStartColour(List<Color> palette)
    {
        if (palette.Count == 1)
        {
            return new ParticleSystem.MinMaxGradient(Shade(palette[0], -colourVariation), Shade(palette[0], colourVariation * 0.6f));
        }

        // A gradient with hard steps; "Random Color" picks a random point on it.
        // Unity allows 8 colour keys, so with more than 4 colours the shades are dropped.
        bool withShades = palette.Count <= 4;
        List<Color> swatches = new List<Color>();
        foreach (Color c in palette)
        {
            if (withShades)
            {
                swatches.Add(Shade(c, -colourVariation));
                swatches.Add(Shade(c, colourVariation * 0.6f));
            }
            else
            {
                swatches.Add(c);
            }
        }
        if (swatches.Count > 8) swatches.RemoveRange(8, swatches.Count - 8);

        GradientColorKey[] keys = new GradientColorKey[swatches.Count];
        for (int i = 0; i < swatches.Count; i++)
        {
            keys[i] = new GradientColorKey(swatches[i], (i + 1f) / swatches.Count);
        }

        Gradient gradient = new Gradient { mode = GradientMode.Fixed };
        gradient.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });

        return new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };
    }

    // amount < 0 = darker, > 0 = lighter
    private static Color Shade(Color c, float amount)
    {
        Color result = amount < 0f ? Color.Lerp(c, Color.black, -amount) : Color.Lerp(c, Color.white, amount);
        result.a = 1f;
        return result;
    }

    // ---------- Fire ----------

    private void SpawnFire()
    {
        if (fireEffectPrefab == null)
            return;

        GetTop(out Vector3 topCentre, out Vector2 topSize, out Quaternion rotation);

        GameObject fire = Instantiate(fireEffectPrefab, topCentre, rotation, transform);
        fire.name = fireEffectPrefab.name;
        fire.transform.localScale = new Vector3(1f / transform.lossyScale.x, 1f / transform.lossyScale.y, 1f / transform.lossyScale.z);

        // Stretch every box-shaped emitter over the whole top, and scale the amount with the area
        float area = topSize.x * topSize.y;
        foreach (ParticleSystem ps in fire.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.ShapeModule shape = ps.shape;
            if (shape.enabled && shape.shapeType == ParticleSystemShapeType.Box)
            {
                // The fire prefab's emitters are rotated (-90, 0, 0) so they point up: local X = width, local Y = depth
                shape.scale = new Vector3(topSize.x * 0.9f, topSize.y * 0.9f, shape.scale.z);

                ParticleSystem.EmissionModule emission = ps.emission;
                emission.rateOverTimeMultiplier *= area;   // the prefab's rate is per square metre

                ParticleSystem.MainModule main = ps.main;
                main.maxParticles = Mathf.Max(main.maxParticles, Mathf.CeilToInt(emission.rateOverTimeMultiplier * main.startLifetime.constantMax * 1.5f));
            }
        }
    }

    // ---------- Helpers ----------

    // The top face of the incinerator in world space: centre, size (width, depth) and rotation
    private void GetTop(out Vector3 centre, out Vector2 size, out Quaternion rotation)
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null)
        {
            Vector3 scale = transform.lossyScale;
            centre = transform.TransformPoint(box.center + Vector3.up * box.size.y * 0.5f);
            size = new Vector2(Mathf.Abs(box.size.x * scale.x), Mathf.Abs(box.size.z * scale.z));
            rotation = transform.rotation;
            return;
        }

        Renderer rend = GetComponent<Renderer>();
        Bounds b = rend != null ? rend.bounds : new Bounds(transform.position, Vector3.one);
        centre = new Vector3(b.center.x, b.max.y, b.center.z);
        size = new Vector2(b.size.x, b.size.z);
        rotation = Quaternion.identity;
    }

    // Shows the burn zone in the Scene view
    void OnDrawGizmosSelected()
    {
        GetTop(out Vector3 topCentre, out Vector2 topSize, out Quaternion rotation);
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.8f);
        Gizmos.matrix = Matrix4x4.TRS(topCentre + rotation * Vector3.up * (zoneHeight * 0.5f), rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(topSize.x - edgeInset * 2f, zoneHeight, topSize.y - edgeInset * 2f));

        BoxCollider box = GetComponent<BoxCollider>();
        if (burnOnSideHit && box != null)
        {
            Gizmos.color = new Color(1f, 0.4f, 0f, 0.35f);
            Gizmos.matrix = Matrix4x4.TRS(transform.TransformPoint(box.center), transform.rotation, Vector3.one);
            Vector3 size = Vector3.Scale(box.size, transform.lossyScale);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) + Vector3.one * sideMargin * 2f);
        }
    }
}
