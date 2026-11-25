using UnityEngine;

// A patch of grass on the floor under a building, with a ragged edge. Each one picks one of a few patch shapes and a
// random turn and size, so no two look the same. It's a child of its building, so it moves and goes with it.
public class GrassPatch : MonoBehaviour
{
    [SerializeField] private Material[] variants = new Material[0];
    [SerializeField] private Vector2 sizeRange = new Vector2(0.9f, 1.15f);

    void Awake()
    {
        var r = GetComponent<Renderer>();
        if (r != null && variants.Length > 0) r.sharedMaterial = variants[Random.Range(0, variants.Length)];
        transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Quaternion.Euler(90f, 0f, 0f);
        transform.localScale *= Random.Range(sizeRange.x, sizeRange.y);
        transform.localPosition += Vector3.up * Random.Range(0f, 0.008f);   // overlapping patches don't flicker
    }
}
