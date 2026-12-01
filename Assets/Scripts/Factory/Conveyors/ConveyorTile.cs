using System.Collections.Generic;
using UnityEngine;

public class ConveyorTile : MonoBehaviour
{
    public Vector2Int Cell { get; private set; }
    public Dir InSide { get; private set; }
    public Dir OutSide { get; private set; }
    public ConveyorLine Line { get; private set; }
    public ConveyorMachine Machine { get; set; }

    public readonly List<ConveyorItem> Items = new List<ConveyorItem>();

    public bool IsStraight => InSide == OutSide.Opposite();
    public bool IsFirstOfLine => Line != null && Line.Tiles.Count > 0 && Line.Tiles[0] == this;
    public bool IsLastOfLine => Line != null && Line.Tiles.Count > 0 && Line.Tiles[Line.Tiles.Count - 1] == this;
    public float Length => FactoryGrid.Instance.CellSize;
    public float Half => Length * 0.5f;
    public Vector3 Center => FactoryGrid.Instance.CellCenter(Cell) + Vector3.up * ConveyorSystem.Instance.BeltHeight;

    public void Init(ConveyorLine line, Vector2Int cell, Dir inSide, Dir outSide)
    {
        Line = line;
        Cell = cell;
        InSide = inSide;
        OutSide = outSide;
        name = $"Conveyor {cell.x},{cell.y}";
        transform.SetPositionAndRotation(FactoryGrid.Instance.CellCenter(cell), Quaternion.identity);
        FactoryGrid.Instance.Occupy(cell, this);
        ConveyorSystem.Instance.Register(this);
        BuildVisuals();
    }

    public void SetSides(Dir inSide, Dir outSide)
    {
        InSide = inSide;
        OutSide = outSide;
        BuildVisuals();
        foreach (ConveyorItem item in Items)
        {
            if (Machine != null) continue;
            item.ExitSide = OutSide;
            item.ExitDecided = true;
        }
    }

    public void Relocate(Vector2Int cell)
    {
        Cell = cell;
        name = $"Conveyor {cell.x},{cell.y}";
        FactoryGrid.Instance.Occupy(cell, this);
    }


    public bool AcceptsFrom(Dir side) => Machine != null ? Machine.AcceptsFrom(side) : side == InSide;

    public bool TryGetOutput(Dir side, out ConveyorTile tile, out IItemReceiver receiver)
    {
        tile = null;
        receiver = null;
        Component occupant = FactoryGrid.Instance.GetOccupant(Cell + side.Offset());
        if (occupant is ConveyorTile t && t.AcceptsFrom(side.Opposite())) { tile = t; return true; }
        if (occupant is IItemReceiver r) { receiver = r; return true; }
        return false;
    }

    public bool HasOutput(Dir side) => TryGetOutput(side, out _, out _);

    public bool HasRoomAtEntry(float itemLength, float atProgress)
    {
        if (Items.Count == 0) return true;
        ConveyorItem rear = Items[Items.Count - 1];
        return rear.Progress - atProgress >= ConveyorSystem.Instance.Spacing(itemLength, rear.Length);
    }


    public Vector3 EdgePoint(Dir side) => Center + side.ToVector3() * Half;

    public Vector3 PathPoint(ConveyorItem item, out Vector3 direction)
    {
        Vector3 entry = EdgePoint(item.EntrySide);
        if (item.Progress <= Half || !item.ExitDecided)
        {
            direction = Center - entry;
            return Vector3.Lerp(entry, Center, Mathf.Clamp01(item.Progress / Half));
        }
        Vector3 exit = EdgePoint(item.ExitSide);
        direction = exit - Center;
        return Vector3.Lerp(Center, exit, Mathf.Clamp01((item.Progress - Half) / Half));
    }

    public float ProgressNear(Vector3 world)
    {
        Vector3 entry = EdgePoint(InSide), exit = EdgePoint(OutSide);
        float a = ProjectOnSegment(world, entry, Center), b = ProjectOnSegment(world, Center, exit);
        Vector3 flat = new Vector3(world.x, Center.y, world.z);
        bool firstHalf = (flat - Vector3.Lerp(entry, Center, a)).sqrMagnitude < (flat - Vector3.Lerp(Center, exit, b)).sqrMagnitude;
        return firstHalf ? a * Half : Half + b * Half;
    }

    private static float ProjectOnSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        ab.y = 0f;
        Vector3 ap = p - a;
        ap.y = 0f;
        return Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
    }


    public bool TryInsert(ConveyorItem item, Dir entrySide, float progress)
    {
        ConveyorSystem sys = ConveyorSystem.Instance;
        progress = Mathf.Clamp(progress, 0f, Length);

        int index = 0;
        while (index < Items.Count && Items[index].Progress > progress) index++;

        if (index > 0 && Items[index - 1].Progress - progress < sys.Spacing(item.Length, Items[index - 1].Length)) return false;
        if (index < Items.Count && progress - Items[index].Progress < sys.Spacing(item.Length, Items[index].Length)) return false;

        item.OnPutOnBelt();
        item.Tile = this;
        item.Progress = progress;
        item.EntrySide = entrySide;
        item.PassedCenter = progress >= Half;
        item.ExitDecided = Machine == null;
        item.ExitSide = OutSide;
        if (Machine != null && item.PassedCenter)
        {
            Dir? exit = Machine.ChooseExit(item);
            item.ExitDecided = exit.HasValue;
            if (exit.HasValue) item.ExitSide = exit.Value;
            else item.Progress = Mathf.Min(item.Progress, Half);
        }
        Items.Insert(index, item);
        item.SetPose(PathPoint(item, out Vector3 dir), dir, 0f);
        return true;
    }

    public void RemoveItem(ConveyorItem item, bool makePhysical)
    {
        Items.Remove(item);
        item.OnTakenOff(makePhysical);
    }

    public void Tick(float dt)
    {
        if (Items.Count == 0) return;
        ConveyorSystem sys = ConveyorSystem.Instance;
        float speed = Line != null ? Line.Speed : 0f;
        int frame = Time.frameCount;

        for (int i = 0; i < Items.Count; i++)
        {
            ConveyorItem item = Items[i];
            if (item == null) { Items.RemoveAt(i); i--; continue; }
            if (item.LastMovedFrame == frame) continue;
            item.LastMovedFrame = frame;

            float target = item.Progress + speed * dt;
            float limit = float.PositiveInfinity;

            if (i > 0) limit = Items[i - 1].Progress - sys.Spacing(item.Length, Items[i - 1].Length);

            if (!item.ExitDecided && target >= Half)
            {
                Dir? exit = Machine != null ? Machine.ChooseExit(item) : OutSide;
                if (exit.HasValue)
                {
                    item.ExitSide = exit.Value;
                    item.ExitDecided = true;
                }
                else
                {
                    limit = Mathf.Min(limit, Half);
                }
            }

            bool handedOver = false;
            ConveyorTile next = null;
            if (item.ExitDecided && i == 0)
            {
                if (TryGetOutput(item.ExitSide, out next, out IItemReceiver receiver))
                {
                    if (next != null)
                    {
                        float rear = next.Items.Count > 0 ? next.Items[next.Items.Count - 1].Progress : float.PositiveInfinity;
                        float nextSpacing = next.Items.Count > 0 ? sys.Spacing(item.Length, next.Items[next.Items.Count - 1].Length) : 0f;
                        limit = Mathf.Min(limit, Length + rear - nextSpacing);
                    }
                    else if (target >= Length && receiver.CanReceive(item, item.ExitSide.Opposite()))
                    {
                        Items.RemoveAt(i);
                        item.OnTakenOff(false);
                        receiver.Receive(item);
                        i--;
                        handedOver = true;
                    }
                    else
                    {
                        limit = Mathf.Min(limit, Length);
                    }
                }
                else
                {
                    limit = Mathf.Min(limit, Length - item.Length * 0.5f);
                }
            }
            else if (item.ExitDecided && Length - item.Progress < item.Length && !HasOutput(item.ExitSide))
            {
                limit = Mathf.Min(limit, Length - item.Length * 0.5f);
            }

            if (handedOver) continue;

            item.Progress = Mathf.Max(item.Progress, Mathf.Min(target, limit));

            if (!item.PassedCenter && item.Progress >= Half)
            {
                item.PassedCenter = true;
                if (Machine != null) Machine.OnItemAtCenter(item);
            }

            if (next != null && item.Progress >= Length)
            {
                Items.RemoveAt(i);
                i--;
                item.Progress -= Length;
                item.Tile = next;
                item.EntrySide = item.ExitSide.Opposite();
                item.PassedCenter = false;
                item.ExitDecided = next.Machine == null;
                item.ExitSide = next.OutSide;
                next.Items.Add(item);
                item.SetPose(next.PathPoint(item, out Vector3 nd), nd, dt);
                continue;
            }

            item.SetPose(PathPoint(item, out Vector3 d), d, dt);
        }
    }


    public void Dismantle()
    {
        foreach (ConveyorItem item in new List<ConveyorItem>(Items))
        {
            if (item != null) RemoveItem(item, true);
        }
        if (Machine != null) Machine.Remove();
        if (FactoryGrid.Instance != null) FactoryGrid.Instance.Release(Cell, this);
        if (ConveyorSystem.Instance != null) ConveyorSystem.Instance.Unregister(this);
    }


    private GameObject blocker;

    private void BuildVisuals()
    {
        ConveyorSystem sys = ConveyorSystem.Instance;
        float height = sys.BeltHeight;
        var col = GetComponent<BoxCollider>();
        if (col == null) col = gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, height * 0.5f, 0f);
        col.size = new Vector3(Length * 0.98f, height, Length * 0.98f);
        if (FactoryLayers.Items >= 0) gameObject.layer = FactoryLayers.Items;

        if (blocker != null) Destroy(blocker);
        blocker = new GameObject("Deck");
        blocker.transform.SetParent(transform, false);
        blocker.layer = 0;
        float width = sys.CardWidth + 0.1f;
        AddDeckHalf(InSide, width, height);
        AddDeckHalf(OutSide, width, height);
    }

    private void AddDeckHalf(Dir side, float width, float height)
    {
        Vector3 dir = side.ToVector3();
        float length = Half + width * 0.5f;
        var box = blocker.AddComponent<BoxCollider>();
        box.center = dir * ((Half - width * 0.5f) * 0.5f) + Vector3.up * (height * 0.5f);
        box.size = Mathf.Abs(dir.x) > 0.5f ? new Vector3(length, height, width) : new Vector3(width, height, length);
    }
}
