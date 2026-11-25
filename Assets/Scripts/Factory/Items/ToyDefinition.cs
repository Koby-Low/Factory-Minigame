using System;
using UnityEngine;

// One type of toy. Every toy of the same type is worth the same and weighs the same
// (unless it's reduced, damaged or golden).
[CreateAssetMenu(fileName = "New Toy", menuName = "Toy Factory/Toy Definition")]
public class ToyDefinition : ScriptableObject
{
    [Serializable]
    public class Part
    {
        public string name = "Part";
        [Tooltip("Bone names of this part, comma-separated. A damaged toy can be missing a part: these bones disappear.")]
        public string bones = "";
        [Tooltip("Can this part go missing on a damaged toy? (The body can't.)")]
        public bool canGoMissing = true;
        [Tooltip("Where this part's box goes in the inspection screen (0-1 across, 0-1 down) and how big it is.")]
        public Rect screenRect = new Rect(0.4f, 0.4f, 0.2f, 0.2f);
    }

    public string toyName = "Teddy Bear";
    [Tooltip("The toy prefab (needs a Toy component on its root, tagged Toy).")]
    public GameObject prefab;
    [Tooltip("Sale price of a normal one, in euros.")]
    public float value = 10f;
    [Tooltip("Heavier toys make boxes on the conveyor get damaged faster. 1 = normal.")]
    public float weight = 1f;
    [Tooltip("How often this toy comes out of the chute compared to the other toy types.")]
    public float spawnWeight = 1f;

    [Header("Body parts (inspection screen + damage)")]
    public Part[] parts = new Part[0];

    [Header("Looks per quality (blockout)")]
    [Tooltip("Reduced toys have a small defect: for now, a different tint.")]
    public Color reducedTint = new Color(0.62f, 0.78f, 0.55f, 1f);
    [Tooltip("Golden toys use this material.")]
    public Material goldenMaterial;
}
