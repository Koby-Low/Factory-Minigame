using UnityEngine;

// One type of toy (for now only the top hat). Every toy of a type is worth the same and weighs the same,
// unless it's reduced, damaged or golden.
[CreateAssetMenu(fileName = "New Toy", menuName = "Toy Factory/Toy Definition")]
public class ToyDefinition : ScriptableObject
{
    public string toyName = "Top hat";
    [Tooltip("The toy prefab (with a Toy component on its root).")]
    public GameObject prefab;
    [Tooltip("Sale price of a normal one, in euros.")]
    public float value = 10f;
    [Tooltip("Heavier toys make cups on the belt get damaged more easily. 1 = normal.")]
    public float weight = 1f;

    [Header("Looks per quality")]
    [Tooltip("A reduced toy has a small defect: it gets this tint.")]
    public Color reducedTint = new Color(0.62f, 0.78f, 0.55f, 1f);
    [Tooltip("A damaged toy is missing this part (the name of a child object of the prefab).")]
    public string partThatGoesMissing = "Band";
    [Tooltip("A golden toy uses this material.")]
    public Material goldenMaterial;
}
