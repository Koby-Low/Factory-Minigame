using UnityEngine;

// The four grid directions. North = +Z, East = +X.
public enum Dir { North = 0, East = 1, South = 2, West = 3 }

public static class DirUtil
{
    public static Vector2Int Offset(this Dir d)
    {
        switch (d)
        {
            case Dir.North: return new Vector2Int(0, 1);
            case Dir.East: return new Vector2Int(1, 0);
            case Dir.South: return new Vector2Int(0, -1);
            default: return new Vector2Int(-1, 0);
        }
    }

    public static Dir Opposite(this Dir d) => (Dir)(((int)d + 2) % 4);
    public static Dir Clockwise(this Dir d) => (Dir)(((int)d + 1) % 4);
    public static Dir CounterClockwise(this Dir d) => (Dir)(((int)d + 3) % 4);

    public static Vector3 ToVector3(this Dir d)
    {
        Vector2Int o = d.Offset();
        return new Vector3(o.x, 0f, o.y);
    }

    public static Quaternion ToRotation(this Dir d) => Quaternion.Euler(0f, (int)d * 90f, 0f);

    // Direction from one cell to a neighbouring cell
    public static bool TryFromOffset(Vector2Int offset, out Dir dir)
    {
        for (int i = 0; i < 4; i++)
        {
            if (((Dir)i).Offset() == offset) { dir = (Dir)i; return true; }
        }
        dir = Dir.North;
        return false;
    }
}
