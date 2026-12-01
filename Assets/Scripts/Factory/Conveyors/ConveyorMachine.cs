using System.Collections.Generic;
using UnityEngine;

public abstract class ConveyorMachine : FactoryComponent
{
    public ConveyorTile Tile { get; private set; }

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
        foreach (ConveyorItem item in tile.Items)
            if (!item.PassedCenter) item.ExitDecided = false;
    }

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

    public virtual bool AcceptsFrom(Dir side) => side == Tile.InSide;

    public virtual bool CanOutputTo(Dir side) => side == Forward;

    public virtual Dir? ChooseExit(ConveyorItem item) => Forward;

    public virtual void OnItemAtCenter(ConveyorItem item) { }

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
