using System.Collections.Generic;
using UnityEngine;

// Drops toys every so often into the bin in front of it (the cell it faces).
// Put an automatic boxer in the bin's place and the toys go straight into boxes instead.
public class FactoryChute : GridBuilding
{
    [Header("Toys")]
    [SerializeField] private List<ToyDefinition> toys = new List<ToyDefinition>();
    [Tooltip("Seconds between toys before upgrades.")]
    [SerializeField] private float baseInterval = 6f;
    [Range(0f, 1f)] [SerializeField] private float goldenChance = 0.03f;
    [Range(0f, 1f)] [SerializeField] private float damagedChance = 0.07f;
    [Range(0f, 1f)] [SerializeField] private float reducedChance = 0.12f;

    [Header("Bin")]
    [SerializeField] private ChuteBin binPrefab;
    [Tooltip("The chute waits while this many toys are lying in the bin.")]
    [SerializeField] private int binCapacity = 6;
    [Tooltip("Height above the bin where toys appear.")]
    [SerializeField] private float dropHeight = 4f;

    public Vector2Int OutputCell => Cell + Facing.Offset();
    public ChuteBin Bin { get; private set; }
    public AutoBoxer Boxer { get; set; }
    public override bool CanRemove => PaidPrice > 0f;   // the starting chute stays

    private float timer;

    private float Interval => baseInterval * Mathf.Pow(0.85f, UpgradeLevel(0));

    public override string GroupName => "Toy chutes";

    protected override List<Upgrade> CreateUpgrades() => new List<Upgrade>
    {
        new Upgrade("Toy speed", 10, 40f, 1.7f, level => $"a toy every {baseInterval * Mathf.Pow(0.85f, level):0.0} s"),
    };

    public override string Status
    {
        get
        {
            string where = Boxer != null ? "Toys go straight into the automatic boxer" : $"Bin: {(Bin != null ? Bin.CountToys() : 0)}/{binCapacity} toys";
            return $"{where}\nNext toy in {Mathf.Max(0f, Interval - timer):0.0} s";
        }
    }

    public bool CanPlaceAt(Vector2Int cell, Dir facing)
    {
        FactoryGrid grid = FactoryGrid.Instance;
        return grid.IsFree(cell) && grid.IsFree(cell + facing.Offset());
    }

    // Like CanPlaceAt, but its own cells (where it stands now) count as free
    public bool CanMoveTo(Vector2Int cell, Dir facing)
    {
        FactoryGrid grid = FactoryGrid.Instance;
        bool Free(Vector2Int c) => grid.IsBuildable(c) && (grid.GetOccupant(c) == null || Owns(grid.GetOccupant(c)));
        return Free(cell) && Free(cell + facing.Offset());
    }

    public override bool Owns(Component occupant) => occupant == this || (occupant != null && (occupant == Bin || occupant == Boxer));

    // The bin (or automatic boxer) moves along with the chute
    public override void MoveTo(Vector2Int cell, Dir facing)
    {
        FactoryGrid grid = FactoryGrid.Instance;
        grid.Release(Cell, this);
        if (Bin != null) grid.Release(OutputCell, Bin);
        if (Boxer != null) grid.Release(OutputCell, Boxer);

        SetCell(cell, facing);
        if (Bin != null)
        {
            Bin.transform.SetPositionAndRotation(grid.CellCenter(OutputCell), facing.ToRotation());
            Bin.Init(this, OutputCell);
            if (Boxer != null) Bin.SetReplaced(true);
        }
        if (Boxer != null) Boxer.FollowChute();
    }

    public override void Place(Vector2Int cell, Dir facing)
    {
        base.Place(cell, facing);
        if (binPrefab != null)
        {
            Bin = Instantiate(binPrefab, FactoryGrid.Instance.CellCenter(OutputCell), facing.ToRotation(), transform);
            Bin.Init(this, OutputCell);
        }
    }

    void Update()
    {
        if (toys.Count == 0) return;
        timer += Time.deltaTime;
        if (timer < Interval) return;

        ToyDefinition toy = PickToy();
        ToyQuality quality = RollQuality();

        if (Boxer != null)
        {
            if (!Boxer.CanTake) return;   // boxer is full: wait
            Boxer.Take(toy, quality);
        }
        else
        {
            if (Bin == null || Bin.CountToys() >= binCapacity) return;   // bin is full: wait
            SpawnToy(toy, quality);
        }
        timer = 0f;
    }

    public GameObject SpawnToy(ToyDefinition toy, ToyQuality quality)
    {
        if (toy == null || toy.prefab == null) return null;
        Vector3 position = FactoryGrid.Instance.CellCenter(OutputCell) + Vector3.up * dropHeight + Random.insideUnitSphere * 0.2f;
        GameObject go = Instantiate(toy.prefab, position, Random.rotation);
        Toy t = go.GetComponent<Toy>();
        if (t == null) t = go.AddComponent<Toy>();
        if (t.Definition == null) t.Definition = toy;
        t.SetQuality(quality);
        return go;
    }

    private ToyDefinition PickToy()
    {
        float total = 0f;
        foreach (ToyDefinition t in toys) if (t != null) total += Mathf.Max(0f, t.spawnWeight);
        float roll = Random.value * total;
        foreach (ToyDefinition t in toys)
        {
            if (t == null) continue;
            roll -= Mathf.Max(0f, t.spawnWeight);
            if (roll <= 0f) return t;
        }
        return toys[0];
    }

    private ToyQuality RollQuality()
    {
        float r = Random.value;
        if (r < goldenChance) return ToyQuality.Golden;
        r -= goldenChance;
        if (r < damagedChance) return ToyQuality.Damaged;
        r -= damagedChance;
        if (r < reducedChance) return ToyQuality.Reduced;
        return ToyQuality.Normal;
    }

    protected override void OnRemoved()
    {
        base.OnRemoved();
        if (Bin != null) FactoryGrid.Instance.Release(OutputCell, Bin);
        if (Boxer != null) Boxer.Remove();
    }
}
