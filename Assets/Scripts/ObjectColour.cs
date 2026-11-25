using System.Collections.Generic;
using UnityEngine;

// Works out the "general colour" of an object: its textures sampled where the mesh
// actually uses them, times the material colours. Used by the Incinerator (particle colour)
// and the Box (remembers the colour of the toy inside).
public static class ObjectColour
{
    // Average colour per mesh + material, so it is only worked out once per toy type
    private static readonly Dictionary<(Mesh, Material), Color> colourCache = new Dictionary<(Mesh, Material), Color>();
    private static readonly Dictionary<Texture, Texture2D> readableTextures = new Dictionary<Texture, Texture2D>();

    // The visible mesh renderers of an object and its children
    public static List<Renderer> GetRenderers(GameObject obj)
    {
        List<Renderer> renderers = new List<Renderer>();
        foreach (Renderer r in obj.GetComponentsInChildren<Renderer>())
        {
            if (r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer))
                renderers.Add(r);
        }
        return renderers;
    }

    public static Color Of(GameObject obj)
    {
        return Of(GetRenderers(obj));
    }

    public static Color Of(List<Renderer> renderers)
    {
        Color sum = Color.clear;
        int n = 0;

        foreach (Renderer r in renderers)
        {
            Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null) continue;
                sum += GetColour(mesh, m);
                n++;
            }
        }

        return n > 0 ? sum / n : Color.grey;
    }

    private static Color GetColour(Mesh mesh, Material material)
    {
        if (colourCache.TryGetValue((mesh, material), out Color cached))
            return cached;

        Color tint = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor")
                   : material.HasProperty("_Color") ? material.GetColor("_Color")
                   : Color.white;

        Color texColour = Color.white;
        Texture tex = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : material.mainTexture;
        if (tex != null)
        {
            Texture2D readable = GetReadableCopy(tex);
            texColour = (mesh != null && mesh.isReadable && mesh.uv.Length > 0)
                ? AverageAtUVs(readable, mesh.uv)
                : AverageAllPixels(readable);
        }

        Color result = tint * texColour;
        result.a = 1f;
        colourCache[(mesh, material)] = result;
        return result;
    }

    // Sample the texture where the mesh actually uses it (ignores empty space in the texture)
    private static Color AverageAtUVs(Texture2D tex, Vector2[] uvs)
    {
        int step = Mathf.Max(1, uvs.Length / 2000);
        Color sum = Color.clear;
        int n = 0;
        for (int i = 0; i < uvs.Length; i += step)
        {
            sum += tex.GetPixelBilinear(uvs[i].x, uvs[i].y);
            n++;
        }
        return sum / n;
    }

    private static Color AverageAllPixels(Texture2D tex)
    {
        Color sum = Color.clear;
        float weight = 0f;
        foreach (Color c in tex.GetPixels())
        {
            sum += c * c.a;   // ignore transparent pixels
            weight += c.a;
        }
        return weight > 0f ? sum / weight : Color.white;
    }

    // Textures usually aren't CPU-readable, so copy a small version through the GPU
    private static Texture2D GetReadableCopy(Texture source)
    {
        if (readableTextures.TryGetValue(source, out Texture2D copy) && copy != null)
            return copy;

        const int size = 128;
        RenderTexture rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, rt);

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        copy = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
        copy.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        copy.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        readableTextures[source] = copy;
        return copy;
    }
}
