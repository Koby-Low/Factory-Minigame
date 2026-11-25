using System.Collections.Generic;
using UnityEngine;

// A machine that sits on top of a straight conveyor tile and decides what happens to the boxes passing through.
// Splitter, merger, scanner and sorter all derive from this.
public abstract class ConveyorMachine : FactoryComponent
{
    public ConveyorTile Tile { get; private set; }

    // Forward / left / right as seen by a box travelling over the tile
    protected Dir Forward => Tile.OutSide;
    protected Dir Left => Tile.OutSide.CounterClockwise();
    protected Dir Right => Tile.OutSide.Clockwise();

    private int roundRobin;

    public virtual void AttachTo(ConveyorTile tile)
    {
        Tile = tile;
        tile.Machine = this;
        transform.SetPositionAndRotation(FactoryGrid.Instance.CellCenter(tile.Cell), tile.OutSide.ToRotation());
        transform.SetParent(tile.transform, true);
        FaceLabelsUp();
        // Boxes already past the middle keep going; the rest let the machine decide
        foreach (ConveyorItem item in tile.Items)
            if (!item.PassedCenter) item.ExitDecided = false;
        ConveyorSystem.Instance.RebuildNetworksSoon();
    }

    // Moves the machine to another straight belt tile (the caller checked it's free)
    public void MoveTo(ConveyorTile tile)
    {
        Detach();
        AttachTo(tile);
    }

    public override bool Owns(Component occupant) => occupant is ConveyorTile t && t == Tile;

    protected override void OnRemoved() => Detach();

    private void Detach()
    {
        if (Tile != null && Tile.Machine == this)
        {
            Tile.Machine = null;
            foreach (ConveyorItem item in Tile.Items)
            {
                if (item.ExitDecided) continue;
                item.ExitDecided = true;
                item.ExitSide = Tile.OutSide;
            }
        }
    }

    // Which sides take boxes in
    public virtual bool AcceptsFrom(Dir side) => side == Tile.InSide;

    // Which sides this machine can send boxes out of (for auto-connecting new belts)
    public virtual bool CanOutputTo(Dir side) => side == Forward;

    // Which way a box goes when it reaches the middle. null = it waits there.
    public virtual Dir? ChooseExit(ConveyorItem item) => Forward;

    // A box reached the middle of the tile
    public virtual void OnItemAtCenter(ConveyorItem item) { }

    // Picks one of the candidate exits, taking turns, preferring exits that aren't backed up
    protected Dir? PickExit(List<Dir> candidates, ConveyorItem item)
    {
        if (candidates.Count == 0) return null;

        var free = new List<Dir>();
        foreach (Dir d in candidates)
        {
            if (!Tile.TryGetOutput(d, out ConveyorTile next, out _) || next == null || next.HasRoomAtEntry(item.Length, 0f))
                free.Add(d);
        }
        List<Dir> pool = free.Count > 0 ? free : candidates;
        roundRobin++;
        return pool[roundRobin % pool.Count];
    }

    protected List<Dir> ConnectedExits(params Dir[] sides)
    {
        var list = new List<Dir>();
        foreach (Dir d in sides)
            if (Tile.HasOutput(d)) list.Add(d);
        return list;
    }
}
