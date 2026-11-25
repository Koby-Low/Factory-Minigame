using UnityEngine;

// A short text that floats up and fades out in the world (e.g. "+€10" at a shipping point).
public class FloatingText : MonoBehaviour
{
    private static Font font;

    private TextMesh text;
    private float age;
    private const float Lifetime = 1.4f;
    private Color colour;

    public static void Spawn(string message, Vector3 position, Color colour)
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var go = new GameObject("Floating Text");
        go.transform.position = position;
        var mesh = go.AddComponent<TextMesh>();
        mesh.text = message;
        mesh.font = font;
        mesh.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        mesh.fontSize = 64;
        mesh.characterSize = 0.06f;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.color = colour;
        var floating = go.AddComponent<FloatingText>();
        floating.text = mesh;
        floating.colour = colour;
    }

    void LateUpdate()
    {
        age += Time.deltaTime;
        transform.position += Vector3.up * (1.2f * Time.deltaTime);
        Camera cam = Camera.main;
        if (cam != null) transform.rotation = cam.transform.rotation;
        Color c = colour;
        c.a = 1f - Mathf.Clamp01((age - Lifetime * 0.5f) / (Lifetime * 0.5f));
        text.color = c;
        if (age >= Lifetime) Destroy(gameObject);
    }
}
