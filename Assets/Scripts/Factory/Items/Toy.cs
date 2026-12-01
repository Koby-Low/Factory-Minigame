using UnityEngine;

public enum ToyQuality
{
    Normal,
    Reduced,
    Damaged,
    Golden,
}

public class Toy : MonoBehaviour
{
    [SerializeField] private ToyDefinition definition;

    public ToyDefinition Definition { get => definition; set => definition = value; }
    public ToyQuality Quality { get; private set; } = ToyQuality.Normal;
    public Vector3 BaseScale { get; private set; } = Vector3.one;
    public bool Locked { get; set; }

    void Awake()
    {
        BaseScale = transform.localScale;
        FactoryLayers.SetItemLayer(gameObject);
    }

    public void SetQuality(ToyQuality quality)
    {
        Quality = quality;
        if (definition == null) return;

        if (quality == ToyQuality.Golden && definition.goldenMaterial != null)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                Material[] materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = definition.goldenMaterial;
                r.sharedMaterials = materials;
            }
        }
        else if (quality == ToyQuality.Reduced)
        {
            var block = new MaterialPropertyBlock();
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                Color own = r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : Color.white;
                block.SetColor("_BaseColor", own * definition.reducedTint);
                r.SetPropertyBlock(block);
            }
        }
        else if (quality == ToyQuality.Damaged)
        {
            foreach (Transform part in GetComponentsInChildren<Transform>())
                if (part.name == definition.partThatGoesMissing) part.gameObject.SetActive(false);
        }
    }
}
