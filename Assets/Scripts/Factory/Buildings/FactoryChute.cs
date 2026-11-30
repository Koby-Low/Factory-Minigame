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
    [Tooltip("Seconds between toys with every Toy speed upgrade (faster than a non-upgraded belt can take the cups away).")]
    [SerializeField] private float fastestInterval = 0.4f;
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
    [Tooltip("The teapot model: lifts up and tips forward each time a toy comes out.")]
    [SerializeField] private Transform pourModel;
    [SerializeField] private float pourLift = 0.5f;
    [SerializeField] private float pourTilt = 24f;

    public Vector2Int OutputCell => Cell + Facing.Offset();
    public ChuteBin Bin { get; private set; }
    public AutoBoxer Boxer { get; set; }
    public Transform Spout => spout;
    public override bool CanRemove => PaidPrice > 0f;   // the starting chute stays

    private float timer;
    private Vector3 modelRestPosition;
    private Quaternion modelRestRotation;
    private Coroutine pouring;

    private const int SpeedLevels = 10;
    private float Interval => IntervalAt(UpgradeLevel(0));
    private float IntervalAt(int level) => Upgrade.Curve(baseInterval, fastestInterval, level, SpeedLevels);
    // How fast the pour and the toy's way out play (1 = normal; smaller when it's upgraded to make toys quickly)
    public float Tempo => Mathf.Clamp(Interval / 1.6f, 0.25f, 1f);

    public override string GroupName => "Toy chutes";

    protected override List<Upgrade> CreateUpgrades() => new List<Upgrade>
    {
        new Upgrade("Toy speed", SpeedLevels, 40f, 1.7f, level => $"a toy every {IntervalAt(level):0.0#} s"),
    };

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

    void Awake()
    {
        if (pourModel != null)
        {
            modelRestPosition = pourModel.localPosition;
            modelRestRotation = pourModel.localRotation;
        }
    }

    // The teapot lifts, tips forward while the toy comes out of the spout, and settles back down
    public void PlayPour()
    {
        FactoryAudio.Play(FactoryAudio.Sound.HatSpawn, spout != null ? spout.position : transform.position);
        if (pourModel == null) return;
        if (pouring != null) StopCoroutine(pouring);
        pouring = StartCoroutine(Pour());
    }

    private System.Collections.IEnumerator Pour()
    {
        float rise = 0.3f * Tempo, hold = 0.55f * Tempo, settle = 0.45f * Tempo;
        Vector3 fromPosition = pourModel.localPosition;
        Quaternion fromRotation = pourModel.localRotation;
        Vector3 upPosition = modelRestPosition + Vector3.up * pourLift;
        Quaternion tipped = modelRestRotation * Quaternion.Euler(pourTilt, 0f, 0f);   // top forward, spout down

        for (float time = 0f; time < rise; time += Time.deltaTime)
        {
            float e = 1f - Mathf.Pow(1f - time / rise, 3f);   // quick start, soft stop
            pourModel.SetLocalPositionAndRotation(Vector3.Lerp(fromPosition, upPosition, e), Quaternion.Slerp(fromRotation, tipped, e));
            yield return null;
        }
        for (float time = 0f; time < hold; time += Time.deltaTime)
        {
            // A little extra tip while it pours
            float extra = Mathf.Sin(time / hold * Mathf.PI) * 0.25f;
            pourModel.SetLocalPositionAndRotation(upPosition, modelRestRotation * Quaternion.Euler(pourTilt * (1f + extra), 0f, 0f));
            yield return null;
        }
        for (float time = 0f; time < settle; time += Time.deltaTime)
        {
            float t = time / settle;
            float e = t * t * (3f - 2f * t);
            pourModel.SetLocalPositionAndRotation(Vector3.Lerp(upPosition, modelRestPosition, e), Quaternion.Slerp(tipped, modelRestRotation, e));
            yield return null;
        }
        pourModel.SetLocalPositionAndRotation(modelRestPosition, modelRestRotation);
        pouring = null;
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
