using System.Collections.Generic;
using UnityEngine;

public class CardRibbon : MonoBehaviour
{
    private const int BendPoints = 8;

    private ConveyorLine line;
    private LineRenderer strip;
    private readonly List<Vector3> points = new List<Vector3>();

    void Awake()
    {
        line = GetComponent<ConveyorLine>();

        var go = new GameObject("Cards");
        go.transform.SetParent(transform, false);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.layer = gameObject.layer;
        strip = go.AddComponent<LineRenderer>();
        strip.useWorldSpace = false;
        strip.alignment = LineAlignment.TransformZ;
        strip.textureMode = LineTextureMode.Tile;
        strip.generateLightingData = true;
        strip.widthMultiplier = ConveyorSystem.Instance.CardWidth;
        strip.sharedMaterial = ConveyorSystem.Instance.CardMaterial;
    }

    void LateUpdate()
    {
        if (line.Tiles.Count == 0) return;
        float half = FactoryGrid.Instance.CellSize * 0.5f;
        Vector3 up = Vector3.up * (ConveyorSystem.Instance.BeltHeight - 0.02f);

        points.Clear();
        points.Add(line.Tiles[0].transform.localPosition + up + line.Tiles[0].InSide.ToVector3() * half);
        foreach (ConveyorTile t in line.Tiles)
        {
            Vector3 c = t.transform.localPosition + up;
            Vector3 a = c + t.InSide.ToVector3() * half;
            Vector3 b = c + t.OutSide.ToVector3() * half;
            if (t.IsStraight) { points.Add(b); continue; }
            Vector3 corner = c + (t.InSide.ToVector3() + t.OutSide.ToVector3()) * half;
            for (int k = 1; k <= BendPoints; k++)
                points.Add(corner + Vector3.Slerp(a - corner, b - corner, k / (float)BendPoints));
        }

        Quaternion intoStrip = Quaternion.Inverse(strip.transform.localRotation);
        strip.positionCount = points.Count;
        for (int i = 0; i < points.Count; i++) strip.SetPosition(i, intoStrip * points[i]);
    }
}
