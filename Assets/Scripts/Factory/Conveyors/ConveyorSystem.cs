using System.Collections.Generic;
using UnityEngine;

// Runs all conveyors: moves the boxes every frame and checks for damage every few seconds.
// Also builds new conveyor lines.
public class ConveyorSystem : MonoBehaviour
{
    public static ConveyorSystem Instance { get; private set; }

    [Header("Belts")]
    [Tooltip("Height of the belt surface above the floor.")]
    [SerializeField] private float beltHeight = 0.3f;
    [Tooltip("Belt width as a fraction of a cell.")]
    [Range(0.3f, 1f)] [SerializeField] private float beltWidth = 0.75f;
    [Tooltip("Belt speed before upgrades, in metres per second.")]
    [SerializeField] private float baseSpeed = 1f;
    [Tooltip("Gap left between queued boxes, in metres. Small = queued boxes nearly touch.")]
    [SerializeField] private float queueGap = 0.05f;

    [Header("Damage")]
    [Tooltip("How often every box on a belt rolls for damage, in seconds.")]
    [SerializeField] private float damageCheckInterval = 10f;
    [Tooltip("Boxes closer than this (gap between them, in metres) can get damaged. The closer, the higher the chance.")]
    [SerializeField] private float damageDistance = 0.6f;
    [Tooltip("Chance of damage for touching boxes with a normal toy (weight 1) in a basic box.")]
    [Range(0f, 1f)] [SerializeField] private float maxDamageChance = 0.35f;
    [Tooltip("Weight used for an empty box.")]
    [SerializeField] private float emptyBoxWeight = 0.5f;

    [Header("Look (blockout)")]
    [SerializeField] private Material beltMaterial;
    [SerializeField] private Material arrowMaterial;
    [SerializeField] private ConveyorLever leverPrefab;

    public float BeltHeight => beltHeight;
    public float BeltWidth => beltWidth;
    public float BaseSpeed => baseSpeed;
    public Material BeltMaterial => beltMaterial;
    public Material ArrowMaterial => arrowMaterial;
    public float DamageDistance => damageDistance;

    private readonly List<ConveyorTile> tiles = new List<ConveyorTile>();
    private readonly List<ConveyorItem> scratch = new List<ConveyorItem>();
    private float damageTimer;

    void Awake()
    {
        Instance = this;
    }

    public void Register(ConveyorTile tile) => tiles.Add(tile);
    public void Unregister(ConveyorTile tile) => tiles.Remove(tile);
    public void Unregister(ConveyorLine line) { lines.Remove(line); RebuildNetworksSoon(); }

    public IReadOnlyList<ConveyorLine> Lines => lines;
    private readonly List<ConveyorLine> lines = new List<ConveyorLine>();
    private bool networksDirty;

    // Something was built, moved or removed: work out which lines are connected (at the end of this frame)
    public void RebuildNetworksSoon() => networksDirty = true;

    void LateUpdate()
    {
        if (networksDirty) RebuildNetworks();
    }

    // Lines that pass boxes to each other (directly or through a splitter/merger) form one network.
    // The oldest line in a network keeps its lever and controls all of them.
    public void RebuildNetworks()
    {
        networksDirty = false;
        lines.RemoveAll(l => l == null);
        var parent = new Dictionary<ConveyorLine, ConveyorLine>();
        foreach (ConveyorLine l in lines) parent[l] = l;

        ConveyorLine Find(ConveyorLine l)
        {
            while (parent[l] != l) l = parent[l] = parent[parent[l]];
            return l;
        }
        void Union(ConveyorLine a, ConveyorLine b)
        {
            ConveyorLine ra = Find(a), rb = Find(b);
            if (ra == rb) return;
            if (ra.Id < rb.Id) parent[rb] = ra; else parent[ra] = rb;   // the oldest line becomes the root
        }

        foreach (ConveyorLine l in lines)
        {
            foreach (ConveyorTile t in l.Tiles)
            {
                for (int i = 0; i < 4; i++)
                {
                    Dir side = (Dir)i;
                    bool outputs = t.Machine != null ? t.Machine.CanOutputTo(side) : t.OutSide == side;
                    if (!outputs) continue;
                    var next = FactoryGrid.Instance.GetOccupant(t.Cell + side.Offset()) as ConveyorTile;
                    if (next != null && next.Line != null && parent.ContainsKey(next.Line) && next.AcceptsFrom(side.Opposite()))
                        Union(l, next.Line);
                }
            }
        }

        foreach (ConveyorLine l in lines) l.ApplyNetwork(Find(l));
    }

    // Centre-to-centre distance two queued boxes keep
    public float Spacing(float lengthA, float lengthB) => (lengthA + lengthB) * 0.5f + queueGap;

    void Update()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < tiles.Count; i++) tiles[i].Tick(dt);

        damageTimer += dt;
        if (damageTimer >= damageCheckInterval)
        {
            damageTimer = 0f;
            CheckDamage();
        }
    }

    // ---------- Damage ----------

    // Every box close to another box rolls for damage: the closer, the heavier the toy and the cheaper the box,
    // the more likely it gets damaged.
    private void CheckDamage()
    {
        scratch.Clear();
        foreach (ConveyorTile t in tiles)
            foreach (ConveyorItem item in t.Items)
                if (item != null && item.Box != null) scratch.Add(item);

        for (int i = 0; i < scratch.Count; i++)
        {
            ConveyorItem a = scratch[i];
            if (a.Box.IsDamaged) continue;

            float closestGap = float.PositiveInfinity;
            for (int j = 0; j < scratch.Count; j++)
            {
                if (i == j) continue;
                ConveyorItem b = scratch[j];
                float gap = Vector3.Distance(a.transform.position, b.transform.position) - (a.Length + b.Length) * 0.5f;
                closestGap = Mathf.Min(closestGap, gap);
            }

            float chance = DamageChance(a.Box, Mathf.Max(0f, closestGap));
            if (chance > 0f && Random.value < chance) a.Box.MarkDamaged();
        }
    }

    public float DamageChance(Box box, float gap)
    {
        if (gap >= damageDistance) return 0f;
        float closeness = 1f - gap / damageDistance;   // 0 at the edge of the range, 1 touching
        float weight = box.ContentsToy != null ? box.ContentsToy.weight : emptyBoxWeight;
        return Mathf.Clamp01(maxDamageChance * closeness * weight * box.DamageResistance);
    }

    // ---------- Building lines ----------

    public ConveyorLine BuildLine(IReadOnlyList<TileSpec> specs)
    {
        var go = new GameObject("Conveyor line");
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<ConveyorLine>();
        line.Init(specs, leverPrefab);
        lines.Add(line);
        RebuildNetworks();
        return line;
    }

    // The tiles for a drag from one cell to another: along the longer axis first, then a single bend.
    // A one-cell "drag" points the way of `singleDirection`.
    public static List<TileSpec> PlanPath(Vector2Int from, Vector2Int to, Dir singleDirection)
    {
        var cells = new List<Vector2Int> { from };
        Vector2Int d = to - from;
        bool xFirst = Mathf.Abs(d.x) >= Mathf.Abs(d.y);
        Vector2Int c = from;
        for (int pass = 0; pass < 2; pass++)
        {
            bool doX = (pass == 0) == xFirst;
            int steps = doX ? Mathf.Abs(d.x) : Mathf.Abs(d.y);
            Vector2Int step = doX ? new Vector2Int((int)Mathf.Sign(d.x), 0) : new Vector2Int(0, (int)Mathf.Sign(d.y));
            for (int i = 0; i < steps; i++)
            {
                c += step;
                cells.Add(c);
            }
        }

        var specs = new List<TileSpec>();
        for (int i = 0; i < cells.Count; i++)
        {
            Dir outSide;
            if (i < cells.Count - 1) DirUtil.TryFromOffset(cells[i + 1] - cells[i], out outSide);
            else if (cells.Count > 1) DirUtil.TryFromOffset(cells[i] - cells[i - 1], out outSide);
            else outSide = singleDirection;

            Dir inSide;
            if (i > 0) { DirUtil.TryFromOffset(cells[i - 1] - cells[i], out inSide); }
            else inSide = outSide.Opposite();

            specs.Add(new TileSpec { cell = cells[i], inSide = inSide, outSide = outSide });
        }

        // The first tile takes boxes from whatever already points into it (an existing belt end, a boxer, ...)
        if (specs.Count > 0)
        {
            TileSpec first = specs[0];
            for (int i = 0; i < 4; i++)
            {
                Dir side = (Dir)i;
                if (side == first.outSide) continue;
                if (PointsInto(first.cell + side.Offset(), side.Opposite()))
                {
                    first.inSide = side;
                    specs[0] = first;
                    break;
                }
            }
        }
        return specs;
    }

    // Does whatever is in `cell` send boxes out towards `towards`?
    private static bool PointsInto(Vector2Int cell, Dir towards)
    {
        Component occupant = FactoryGrid.Instance.GetOccupant(cell);
        if (occupant is ConveyorTile t) return t.Machine != null ? t.Machine.CanOutputTo(towards) : t.OutSide == towards;
        if (occupant is AutoBoxer boxer) return boxer.Facing == towards;
        return false;
    }
}
