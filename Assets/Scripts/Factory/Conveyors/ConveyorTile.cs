using System.Collections.Generic;
using UnityEngine;

// One grid cell of conveyor belt. Boxes come in on one side (InSide) and leave on another (OutSide):
// straight if those are opposite, a bend otherwise. A machine (splitter, scanner, ...) can sit on a straight tile
// and decide where boxes go.
//
// Boxes follow a path from the middle of the entry edge to the centre of the cell, then to the middle of the exit
// edge. They queue up behind each other: when the line is stopped or blocked they bunch up close together
// (which is when they can get damaged).
public class ConveyorTile : MonoBehaviour
{
    public Vector2Int Cell { get; private set; }
    public Dir InSide { get; private set; }
    public Dir OutSide { get; private set; }
    public ConveyorLine Line { get; private set; }
    public ConveyorMachine Machine { get; set; }

    // Front (furthest along) first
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

    // A new belt was joined onto this end piece: it now takes boxes in / sends them out on other sides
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

    // The line was moved: this tile now sits on another cell (its visuals moved with the line)
    public void Relocate(Vector2Int cell)
    {
        Cell = cell;
        name = $"Conveyor {cell.x},{cell.y}";
        FactoryGrid.Instance.Occupy(cell, this);
    }

    // ---------- Connections ----------

    public bool AcceptsFrom(Dir side) => Machine != null ? Machine.AcceptsFrom(side) : side == InSide;

    // What's on the other side of an edge: another belt that takes boxes from here, or a building that does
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

    // Is there room for another box right at the entry of this tile?
    public bool HasRoomAtEntry(float itemLength, float atProgress)
    {
        if (Items.Count == 0) return true;
        ConveyorItem rear = Items[Items.Count - 1];
        return rear.Progress - atProgress >= ConveyorSystem.Instance.Spacing(itemLength, rear.Length);
    }

    // ---------- Path ----------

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

    // Closest point along this tile's path to a world position (for putting a box down by hand)
    public float ProgressNear(Vector3 world)
    {
        Vector3 entry = EdgePoint(InSide), exit = EdgePoint(OutSide);
        float a = ProjectOnSegment(world, entry, Center) * Half;
        float b = Half + ProjectOnSegment(world, Center, exit) * Half;
        Vector3 pa = Vector3.Lerp(entry, Center, a / Half);
        Vector3 pb = Vector3.Lerp(Center, exit, (b - Half) / Half);
        Vector3 flat = new Vector3(world.x, Center.y, world.z);
        return (flat - pa).sqrMagnitude < (flat - pb).sqrMagnitude ? a : b;
    }

    private static float ProjectOnSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        ab.y = 0f;
        Vector3 ap = p - a;
        ap.y = 0f;
        return Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
    }

    // ---------- Items ----------

    // Puts a box on this tile (keeps the queue in order). Returns false if there's no room there.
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

    // Moves the boxes on this tile; called every frame by the ConveyorSystem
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
            if (item.LastMovedFrame == frame) continue;   // already moved this frame (came from another tile)
            item.LastMovedFrame = frame;

            float target = item.Progress + speed * dt;
            float limit = float.PositiveInfinity;

            // Keep a gap to the box in front on this tile
            if (i > 0) limit = Items[i - 1].Progress - sys.Spacing(item.Length, Items[i - 1].Length);

            // A machine decides the way out when the box reaches the middle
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
                    limit = Mathf.Min(limit, Half);   // nowhere to go yet: wait in the middle
                }
            }

            bool handedOver = false;
            ConveyorTile next = null;
            if (item.ExitDecided && i == 0)
            {
                // Front box: look past the end of the tile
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
                        limit = Mathf.Min(limit, Length);   // waits at the edge until the building takes it
                    }
                }
                else
                {
                    limit = Mathf.Min(limit, Length - item.Length * 0.5f);   // end of the belt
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

            // Onto the next tile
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
                next.Items.Add(item);   // it's the rearmost box there
                item.SetPose(next.PathPoint(item, out Vector3 nd), nd, dt);
                continue;
            }

            item.SetPose(PathPoint(item, out Vector3 d), d, dt);
        }
    }

    // ---------- Removing ----------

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

    // ---------- Colliders ----------

    private GameObject blocker;

    // The tile has no visuals (its line's CardRibbon draws the cards), just colliders:
    // - a whole-cell collider for clicking, on the Items layer, which the player walks through
    // - the "deck": boxes the shape of the cards (an L for a bend) on the Default layer, so the player can't walk over
    //   the belt, and toys or teacups dropped on it land on the cards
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

    // From just behind the centre to the edge on that side
    private void AddDeckHalf(Dir side, float width, float height)
    {
        Vector3 dir = side.ToVector3();
        float length = Half + width * 0.5f;
        var box = blocker.AddComponent<BoxCollider>();
        box.center = dir * ((Half - width * 0.5f) * 0.5f) + Vector3.up * (height * 0.5f);
        box.size = Mathf.Abs(dir.x) > 0.5f ? new Vector3(length, height, width) : new Vector3(width, height, length);
    }
}
