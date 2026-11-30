using System.Collections.Generic;
using UnityEngine;

// A conveyor line: the tiles placed in one click-and-drag. It runs at the belt speed, which is an upgrade shared by
// all conveyor belts. Its CardRibbon draws the playing cards.
public class ConveyorLine : FactoryComponent
{
    private static int lineCounter;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCounter() => lineCounter = 0;

    public readonly List<ConveyorTile> Tiles = new List<ConveyorTile>();

    private const int SpeedLevels = 8;
    public float Speed => SpeedAt(UpgradeLevel(0));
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
            int cups = 0;
            foreach (ConveyorTile t in Tiles) cups += t.Items.Count;
            return $"{Tiles.Count} tiles, {cups} teacups on it\n{Speed:0.0} m/s";
        }
    }

    public void Init(IReadOnlyList<TileSpec> specs)
    {
        lineCounter++;
        DisplayName = "Conveyor line " + lineCounter;
        name = DisplayName;

        foreach (TileSpec spec in specs)
        {
            var go = new GameObject("Conveyor");
            go.transform.SetParent(transform, false);
            var tile = go.AddComponent<ConveyorTile>();
            tile.Init(this, spec.cell, spec.inSide, spec.outSide);
            Tiles.Add(tile);
        }

        gameObject.AddComponent<CardRibbon>();   // the playing cards
    }

    public override bool Owns(Component occupant) => occupant is ConveyorTile t && t.Line == this;

    // This line and every line that passes cups to it or takes cups from it (directly or through a machine), and so
    // on: they're moved together, so they stay connected
    public List<ConveyorLine> Connected()
    {
        var found = new List<ConveyorLine> { this };
        for (int i = 0; i < found.Count; i++)   // the list grows while we go through it
        {
            foreach (ConveyorTile tile in found[i].Tiles)
            {
                for (int d = 0; d < 4; d++)
                {
                    var next = FactoryGrid.Instance.GetOccupant(tile.Cell + ((Dir)d).Offset()) as ConveyorTile;
                    if (next == null || next.Line == null || found.Contains(next.Line)) continue;
                    if (PassesTo(tile, next, (Dir)d) || PassesTo(next, tile, ((Dir)d).Opposite())) found.Add(next.Line);
                }
            }
        }
        return found;
    }

    // Does `from` send cups over its `side` edge into `to`?
    private static bool PassesTo(ConveyorTile from, ConveyorTile to, Dir side)
    {
        bool outputs = from.Machine != null ? from.Machine.CanOutputTo(side) : from.OutSide == side;
        return outputs && to.AcceptsFrom(side.Opposite());
    }

    public override List<Transform> MoveParts() => Connected().ConvertAll(l => l.transform);

    // Moves the whole line by a number of cells (the caller checked the new cells are free)
    public void MoveBy(Vector2Int offset)
    {
        FactoryGrid grid = FactoryGrid.Instance;
        foreach (ConveyorTile t in Tiles) grid.Release(t.Cell, t);
        transform.position += new Vector3(offset.x, 0f, offset.y) * grid.CellSize;
        foreach (ConveyorTile t in Tiles) t.Relocate(t.Cell + offset);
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
