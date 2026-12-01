using System.Collections.Generic;
using UnityEngine;

// The look of a conveyor line: a strip of playing cards that follows the line (round its bends too) and slides along
// at the belt speed. It's one LineRenderer: Unity builds the flat, curved strip from points along the middle of the
// line, and the card material (Card Strip: eight cards with a gap after each) repeats along it. Every belt runs at the
// same speed (Belt speed is one shared upgrade), so ConveyorSystem slides that one material and all belts move.
public class CardRibbon : MonoBehaviour
{
    private const int BendPoints = 8;   // points along each quarter-circle bend

    private ConveyorLine line;
    private LineRenderer strip;
    private readonly List<Vector3> points = new List<Vector3>();

    void Awake()
    {
        line = GetComponent<ConveyorLine>();

        // A LineRenderer lies across its transform's Z axis, so it gets its own object with Z pointing down: the strip
        // lies flat and its lit side faces up
        var go = new GameObject("Cards");
        go.transform.SetParent(transform, false);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.layer = gameObject.layer;
        strip = go.AddComponent<LineRenderer>();
        strip.useWorldSpace = false;   // in the line's own space, so it moves along when the line is moved
        strip.alignment = LineAlignment.TransformZ;
        strip.textureMode = LineTextureMode.Tile;
        strip.generateLightingData = true;   // normals, so the cards are lit like the floor
        strip.widthMultiplier = ConveyorSystem.Instance.CardWidth;
        strip.sharedMaterial = ConveyorSystem.Instance.CardMaterial;
    }

    // Every frame (a line has only a few dozen points): the middle of the line just under the cups, straight across
    // straight tiles and a quarter circle through bends, in the line's own space (tiles sit at fixed spots in it)
    void LateUpdate()
    {
        if (line.Tiles.Count == 0) return;
        float half = FactoryGrid.Instance.CellSize * 0.5f;
        Vector3 up = Vector3.up * (ConveyorSystem.Instance.BeltHeight - 0.02f);

        points.Clear();
        points.Add(line.Tiles[0].transform.localPosition + up + line.Tiles[0].InSide.ToVector3() * half);   // where it starts
        foreach (ConveyorTile t in line.Tiles)
        {
            Vector3 c = t.transform.localPosition + up;
            Vector3 a = c + t.InSide.ToVector3() * half;
            Vector3 b = c + t.OutSide.ToVector3() * half;
            if (t.IsStraight) { points.Add(b); continue; }
            Vector3 corner = c + (t.InSide.ToVector3() + t.OutSide.ToVector3()) * half;   // the bend goes round it
            for (int k = 1; k <= BendPoints; k++)
                points.Add(corner + Vector3.Slerp(a - corner, b - corner, k / (float)BendPoints));
        }

        // The strip object is turned to lie flat, so its points are turned back the other way
        Quaternion intoStrip = Quaternion.Inverse(strip.transform.localRotation);
        strip.positionCount = points.Count;
        for (int i = 0; i < points.Count; i++) strip.SetPosition(i, intoStrip * points[i]);
    }
}
