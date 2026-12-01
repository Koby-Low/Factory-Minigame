using System.Collections.Generic;
using UnityEngine;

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

        gameObject.AddComponent<CardRibbon>();
    }

    public override bool Owns(Component occupant) => occupant is ConveyorTile t && t.Line == this;

    public List<ConveyorLine> Connected()
    {
        var found = new List<ConveyorLine> { this };
        for (int i = 0; i < found.Count; i++)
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

    private static bool PassesTo(ConveyorTile from, ConveyorTile to, Dir side)
    {
        bool outputs = from.Machine != null ? from.Machine.CanOutputTo(side) : from.OutSide == side;
        return outputs && to.AcceptsFrom(side.Opposite());
    }

    public override List<Transform> MoveParts() => Connected().ConvertAll(l => l.transform);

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
    public Dir inSide;
    public Dir outSide;
    public bool IsBend => inSide != outSide.Opposite();
}
