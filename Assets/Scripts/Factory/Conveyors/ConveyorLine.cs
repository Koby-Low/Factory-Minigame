using System.Collections.Generic;
using UnityEngine;

// A conveyor line: the tiles placed in one click-and-drag.
// Lines that are connected to each other (directly, or through a splitter or merger) form one network with one
// lever: the lever on the oldest line of the network stops and starts all of it. The other lines hide their lever.
// Belt speed is an upgrade shared by all conveyor belts.
public class ConveyorLine : FactoryComponent
{
    private static int lineCounter;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCounter() => lineCounter = 0;

    public readonly List<ConveyorTile> Tiles = new List<ConveyorTile>();
    public int Id { get; private set; }
    public ConveyorLever Lever { get; private set; }

    // The line whose lever controls this one (itself if it's the oldest in its network)
    public ConveyorLine NetworkRoot { get; set; }
    private bool ownRunning = true;

    public bool Running => NetworkRoot != null && NetworkRoot != this ? NetworkRoot.Running : ownRunning;
    public float Speed => Running ? SpeedAt(UpgradeLevel(0)) : 0f;
    private const int SpeedLevels = 8;
    private static float SpeedAt(int level) => Upgrade.Curve(ConveyorSystem.Instance.BaseSpeed, ConveyorSystem.Instance.MaxSpeed, level, SpeedLevels);

    public override string GroupName => "Conveyor belts";

    protected override List<Upgrade> CreateUpgrades() => new List<Upgrade>
    {
        new Upgrade("Belt speed", SpeedLevels, 30f, 1.6f, level => $"{SpeedAt(level):0.0} m/s"),
    };

    public override string Status
    {
        get
        {
            int boxes = 0;
            foreach (ConveyorTile t in Tiles) boxes += t.Items.Count;
            string control = NetworkRoot != null && NetworkRoot != this ? $"Controlled by the lever of {NetworkRoot.DisplayName}" : "Has its own lever";
            return $"{Tiles.Count} tiles, {boxes} boxes on it\n{(Running ? "Running" : "STOPPED")}. {control}";
        }
    }

    public void Init(IReadOnlyList<TileSpec> specs, ConveyorLever leverPrefab)
    {
        lineCounter++;
        Id = lineCounter;
        DisplayName = "Conveyor line " + Id;
        name = DisplayName;
        NetworkRoot = this;

        foreach (TileSpec spec in specs)
        {
            var go = new GameObject("Conveyor");
            go.transform.SetParent(transform, false);
            var tile = go.AddComponent<ConveyorTile>();
            tile.Init(this, spec.cell, spec.inSide, spec.outSide);
            Tiles.Add(tile);
        }

        // Lever next to the first tile, on its left side
        if (leverPrefab != null && Tiles.Count > 0)
        {
            ConveyorTile first = Tiles[0];
            Dir left = first.OutSide.CounterClockwise();
            float cell = FactoryGrid.Instance.CellSize;
            Vector3 position = FactoryGrid.Instance.CellCenter(first.Cell) + left.ToVector3() * (cell * 0.5f) - first.OutSide.ToVector3() * (cell * 0.3f);
            Lever = Instantiate(leverPrefab, position, first.OutSide.ToRotation(), transform);
            Lever.Line = this;
            Lever.SetOn(true);
        }

        gameObject.AddComponent<CardRibbon>();   // the playing cards
    }

    // Starts/stops the whole network this line is in
    public void SetRunning(bool running)
    {
        ConveyorLine root = NetworkRoot != null ? NetworkRoot : this;
        root.ownRunning = running;
        foreach (ConveyorLine l in ConveyorSystem.Instance.Lines)
            if (l != null && l.NetworkRoot == root && l.Lever != null) l.Lever.SetOn(running);
    }

    public void ToggleRunning() => SetRunning(!Running);

    // Called by the ConveyorSystem when the networks are worked out again
    public void ApplyNetwork(ConveyorLine root)
    {
        if (NetworkRoot != root && root == this) ownRunning = Running;   // keeps the state it had when it splits off
        NetworkRoot = root;
        if (Lever != null)
        {
            Lever.gameObject.SetActive(root == this);
            Lever.SetOn(Running);
        }
    }

    public override bool Owns(Component occupant) => occupant is ConveyorTile t && t.Line == this;

    // The lines connected to this one (its network): they're selected and moved together
    public List<ConveyorLine> Connected()
    {
        var list = new List<ConveyorLine>();
        ConveyorLine root = NetworkRoot != null ? NetworkRoot : this;
        foreach (ConveyorLine l in ConveyorSystem.Instance.Lines)
            if (l != null && (l == this || l.NetworkRoot == root)) list.Add(l);
        if (!list.Contains(this)) list.Add(this);
        return list;
    }

    public override List<Transform> MoveParts() => Connected().ConvertAll(l => l.transform);

    // Moves the whole line by a number of cells (the caller checked the new cells are free)
    public void MoveBy(Vector2Int offset)
    {
        FactoryGrid grid = FactoryGrid.Instance;
        foreach (ConveyorTile t in Tiles) grid.Release(t.Cell, t);
        transform.position += new Vector3(offset.x, 0f, offset.y) * grid.CellSize;
        foreach (ConveyorTile t in Tiles) t.Relocate(t.Cell + offset);
        ConveyorSystem.Instance.RebuildNetworksSoon();
    }

    protected override void OnRemoved()
    {
        foreach (ConveyorTile tile in Tiles)
        {
            if (tile != null) tile.Dismantle();
        }
        ConveyorSystem.Instance.Unregister(this);
    }

    // Price of a line: each tile, bends cost a bit more
    public static float PriceOf(IReadOnlyList<TileSpec> specs, ShopItem item)
    {
        float total = 0f;
        foreach (TileSpec s in specs) total += s.IsBend ? item.bendPrice : item.price;
        return total;
    }
}

public struct TileSpec
{
    public Vector2Int cell;
    public Dir inSide;    // the side boxes come in from
    public Dir outSide;   // the side boxes leave from
    public bool IsBend => inSide != outSide.Opposite();
}
