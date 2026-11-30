using System.Collections.Generic;
using UnityEngine;

// The teapot: every so often a toy (a top hat) slides out of its spout, small, grows once it's out and falls into
// the bin in front of it (the cell it faces). Put an automatic boxer on the bin and each toy goes into the boxer's
// teacup instead. A second teapot is an endgame item in the store.
public class FactoryChute : GridBuilding
{
    [Header("Toys")]
    [SerializeField] private List<ToyDefinition> toys = new List<ToyDefinition>();
    [Tooltip("Seconds between toys before upgrades.")]
    [SerializeField] private float baseInterval = 6f;
    [Tooltip("Seconds between toys with every Hat speed upgrade (faster than a non-upgraded belt can take the cups away).")]
    [SerializeField] private float fastestInterval = 0.4f;
    [Tooltip("How much more every hat sells for per Hat value upgrade (0.25 = +25% of its base value per level).")]
    [SerializeField] private float valuePerLevel = 0.25f;
    [Range(0f, 1f)] [SerializeField] private float goldenChance = 0.03f;
    [Range(0f, 1f)] [SerializeField] private float damagedChance = 0.07f;
    [Range(0f, 1f)] [SerializeField] private float reducedChance = 0.12f;

    [Header("Bin")]
    [SerializeField] private ChuteBin binPrefab;
    [Tooltip("The chute waits while this many toys are lying in the bin.")]
    [SerializeField] private int binCapacity = 6;
    [Tooltip("Height above the bin where toys appear (only used without a spout).")]
    [SerializeField] private float dropHeight = 4f;
    [Tooltip("The tip of the spout, pointing the way toys come out (a child of the teapot model, so it follows the pour).")]
    [SerializeField] private Transform spout;

    [Header("Pouring")]
    [Tooltip("The teapot model's Animator: its \"Pour\" trigger lifts and tips the teapot (Idle -> Pour -> Idle).")]
    [SerializeField] private Animator pourAnimator;

    public Vector2Int OutputCell => Cell + Facing.Offset();
    public ChuteBin Bin { get; private set; }
    public AutoBoxer Boxer { get; set; }
    public Transform Spout => spout;
    public override bool CanRemove => PaidPrice > 0f;   // the starting chute stays

    private float timer;

    private const int SpeedLevels = 10;
    private float Interval => IntervalAt(UpgradeLevel(0));
    private float IntervalAt(int level) => Upgrade.Curve(baseInterval, fastestInterval, level, SpeedLevels);
    // How fast the pour and the toy's way out play (1 = normal; smaller when it's upgraded to make toys quickly)
    public float Tempo => Mathf.Clamp(Interval / 1.6f, 0.25f, 1f);

    private const int ValueLevels = 10;
    private float ValueAt(int level) => 1f + level * valuePerLevel;
    private float BaseHatValue => toys.Count > 0 ? toys[0].value : 0f;

    public override string GroupName => "Teapots";

    protected override List<Upgrade> CreateUpgrades() => new List<Upgrade>
    {
        new Upgrade("Hat speed", SpeedLevels, 40f, 1.7f, level => $"a hat every {IntervalAt(level):0.0#} s"),
        new Upgrade("Hat value", ValueLevels, 60f, 1.8f, level => $"a good hat sells for {BaseHatValue * ValueAt(level):0.##} €"),
    };

    // What every hat is worth compared to its base value (x1, more with the shared Hat value upgrade). Economy uses
    // it when a cup is sold.
    public static float HatValueMultiplier()
    {
        foreach (FactoryComponent c in All)
            if (c is FactoryChute chute) return chute.ValueAt(chute.UpgradeLevel(1));
        return 1f;
    }

    public override string Status
    {
        get
        {
            string where = Boxer != null ? "Toys go straight into the automatic boxer's teacup" : $"Bin: {(Bin != null ? Bin.CountToys() : 0)}/{binCapacity} toys";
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

    // The automatic boxer on its bin moves along
    public override List<Transform> MoveParts()
    {
        var parts = base.MoveParts();
        if (Boxer != null) parts.Add(Boxer.transform);
        return parts;
    }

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
            if (!Boxer.CanTake) return;   // its teacup isn't ready: wait
            Boxer.Take(this, toy, quality);
        }
        else
        {
            if (Bin == null || Bin.CountToys() >= binCapacity) return;   // bin is full: wait
            SpawnToy(toy, quality);
        }
        timer = 0f;
    }

    // The teapot lifts and tips forward while the toy comes out of the spout (the Pour state of its Animator).
    // When it's upgraded to make toys quickly, the pour plays faster too.
    public void PlayPour()
    {
        FactoryAudio.Play(FactoryAudio.Sound.HatSpawn, spout != null ? spout.position : transform.position);
        if (pourAnimator == null) return;
        pourAnimator.SetFloat("PourSpeed", 1f / Tempo);
        pourAnimator.SetTrigger("Pour");
    }

    void Start()
    {
        if (spout != null) MagicFx.Shimmer(spout, Vector3.zero, 1.5f, 0.15f);   // a little magic steam
    }

    // A toy comes out of the spout and falls into the bin
    public GameObject SpawnToy(ToyDefinition toy, ToyQuality quality)
    {
        Vector3 bin = FactoryGrid.Instance.CellCenter(OutputCell);
        if (spout == null)
            return CreateToy(toy, quality, bin + Vector3.up * dropHeight + Random.insideUnitSphere * 0.2f, Random.rotation);

        GameObject go = CreateToy(toy, quality, spout.position, spout.rotation);
        if (go != null)
        {
            PlayPour();
            SpoutLaunch.ToLanding(go, spout, bin + Vector3.up * 0.3f + Random.insideUnitSphere * 0.12f, Tempo);
        }
        return go;
    }

    // Makes a toy of that type and quality (it isn't launched anywhere yet)
    public GameObject CreateToy(ToyDefinition toy, ToyQuality quality, Vector3 position, Quaternion rotation)
    {
        if (toy == null || toy.prefab == null) return null;
        GameObject go = Instantiate(toy.prefab, position, rotation);
        Toy t = go.GetComponent<Toy>();
        if (t == null) t = go.AddComponent<Toy>();
        if (t.Definition == null) t.Definition = toy;
        t.SetQuality(quality);
        return go;
    }

    private ToyDefinition PickToy() => toys[Random.Range(0, toys.Count)];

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
