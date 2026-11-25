using System.Collections.Generic;
using UnityEngine;

public enum ToyQuality
{
    Normal,
    Reduced,   // small defect, worth a little less
    Damaged,   // big defect (a part is missing), costs money when sold
    Golden,    // rare, worth a lot more
}

public enum PartCondition { Fine, Reduced, Damaged }

// Put this on the root of a toy prefab (tagged "Toy").
// A toy keeps the quality it was spawned with; it never changes afterwards.
// Each body part has a condition (for the inspection screen): a reduced toy has one reduced part,
// a damaged toy is missing a part.
public class Toy : MonoBehaviour
{
    [SerializeField] private ToyDefinition definition;

    public ToyDefinition Definition { get => definition; set => definition = value; }
    public ToyQuality Quality { get; private set; } = ToyQuality.Normal;
    public PartCondition[] Parts { get; private set; } = new PartCondition[0];

    void Awake()
    {
        FactoryLayers.SetItemLayer(gameObject);   // the player walks through toys
        if (definition != null) Parts = new PartCondition[definition.parts.Length];
    }

    public void SetQuality(ToyQuality quality)
    {
        Quality = quality;
        if (definition == null) return;
        Parts = new PartCondition[definition.parts.Length];

        switch (quality)
        {
            case ToyQuality.Reduced:
                if (Parts.Length > 0) Parts[Random.Range(0, Parts.Length)] = PartCondition.Reduced;
                var block = new MaterialPropertyBlock();
                foreach (Renderer r in GetComponentsInChildren<Renderer>())
                {
                    Color own = r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : Color.white;
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", own * definition.reducedTint);
                    r.SetPropertyBlock(block);
                }
                break;

            case ToyQuality.Golden:
                if (definition.goldenMaterial != null)
                {
                    foreach (Renderer r in GetComponentsInChildren<Renderer>())
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++) mats[i] = definition.goldenMaterial;
                        r.sharedMaterials = mats;
                    }
                }
                break;

            case ToyQuality.Damaged:
                RemoveRandomPart();
                break;
        }
    }

    // Shrinks the bones of one part (e.g. the head) to nothing, switches off their colliders, and marks every part
    // whose bones went with it as damaged (no head = no ears either)
    private void RemoveRandomPart()
    {
        var candidates = new List<int>();
        for (int i = 0; i < definition.parts.Length; i++)
            if (definition.parts[i].canGoMissing) candidates.Add(i);
        if (candidates.Count == 0) return;

        int chosen = candidates[Random.Range(0, candidates.Count)];
        var removed = new HashSet<string>(Bones(chosen));
        foreach (string boneName in removed)
        {
            Transform bone = FindDeep(transform, boneName);
            if (bone == null) continue;
            bone.localScale = Vector3.one * 0.001f;
            foreach (Collider c in bone.GetComponents<Collider>()) c.enabled = false;
        }

        for (int i = 0; i < definition.parts.Length; i++)
        {
            List<string> bones = Bones(i);
            if (bones.Count > 0 && bones.TrueForAll(removed.Contains)) Parts[i] = PartCondition.Damaged;
        }
    }

    private List<string> Bones(int part)
    {
        var list = new List<string>();
        foreach (string b in definition.parts[part].bones.Split(','))
            if (!string.IsNullOrWhiteSpace(b)) list.Add(b.Trim());
        return list;
    }

    // The heaviest body part (the body): carrying a ragdoll by it makes the limbs dangle less
    public Rigidbody MainBody
    {
        get
        {
            Rigidbody best = null;
            foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>())
                if (best == null || rb.mass > best.mass) best = rb;
            return best;
        }
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }
}
