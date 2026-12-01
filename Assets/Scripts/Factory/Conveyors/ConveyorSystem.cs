using System.Collections.Generic;
using UnityEngine;

public class ConveyorSystem : MonoBehaviour
{
    public static ConveyorSystem Instance { get; private set; }

    [Header("Belts")]
    [Tooltip("Height of the belt surface above the floor.")]
    [SerializeField] private float beltHeight = 1f;
    [Tooltip("Belt speed before upgrades, in metres per second.")]
    [SerializeField] private float baseSpeed = 1f;
    [Tooltip("Belt speed with every Belt speed upgrade, in metres per second.")]
    [SerializeField] private float maxSpeed = 6f;
    [Tooltip("Gap left between queued boxes, in metres. Small = queued boxes nearly touch.")]
    [SerializeField] private float queueGap = 0.05f;

    [Header("Look: playing cards")]
    [Tooltip("Card width as a fraction of a cell.")]
    [Range(0.3f, 1f)] [SerializeField] private float cardWidth = 0.64f;
    [Tooltip("Card length / width (the card pictures are 500 x 726).")]
    [SerializeField] private float cardAspect = 1.452f;
    [Tooltip("Gap between two cards, in metres.")]
    [SerializeField] private float cardGap = 0.2f;
    [Tooltip("The card strip drawn along every belt: several cards in a row, each followed by a gap.")]
    [SerializeField] private Material cardMaterial;
    [Tooltip("How many cards are in the strip picture.")]
    [SerializeField] private int cardsInStrip = 8;

    public float BeltHeight => beltHeight;
    public float BaseSpeed => baseSpeed;
    public float MaxSpeed => maxSpeed;
    public float CardWidth => FactoryGrid.Instance.CellSize * cardWidth;
    public float CardLength => CardWidth * cardAspect;
    public float CardGap => cardGap;
    public Material CardMaterial { get; private set; }

    private readonly List<ConveyorTile> tiles = new List<ConveyorTile>();
    private float stripLength;
    private float cardSlide;

    void Awake()
    {
        Instance = this;
        if (cardMaterial != null) CardMaterial = new Material(cardMaterial);
    }

    void Start()
    {
        stripLength = cardsInStrip * (CardLength + cardGap);
        if (CardMaterial != null) CardMaterial.SetTextureScale("_BaseMap", new Vector2(1f / stripLength, 1f));
    }

    void OnDestroy()
    {
        if (CardMaterial != null) Destroy(CardMaterial);
    }

    public void Register(ConveyorTile tile) => tiles.Add(tile);
    public void Unregister(ConveyorTile tile) => tiles.Remove(tile);
    public void Unregister(ConveyorLine line) => lines.Remove(line);

    public IReadOnlyList<ConveyorLine> Lines => lines;
    private readonly List<ConveyorLine> lines = new List<ConveyorLine>();

    public float Spacing(float lengthA, float lengthB) => (lengthA + lengthB) * 0.5f + queueGap;

    void Update()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < tiles.Count; i++) tiles[i].Tick(dt);

        if (CardMaterial != null && lines.Count > 0 && stripLength > 0f)
        {
            cardSlide = Mathf.Repeat(cardSlide - lines[0].Speed * dt / stripLength, 1f);
            CardMaterial.SetTextureOffset("_BaseMap", new Vector2(cardSlide, 0f));
        }
    }


    public ConveyorLine BuildLine(IReadOnlyList<TileSpec> specs)
    {
        var go = new GameObject("Conveyor line");
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<ConveyorLine>();
        line.Init(specs);
        lines.Add(line);
        return line;
    }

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
        int last = cells.Count - 1;
        for (int i = 0; i <= last; i++)
        {
            Dir outSide = i < last ? DirUtil.FromOffset(cells[i + 1] - cells[i])
                        : i > 0 ? DirUtil.FromOffset(cells[i] - cells[i - 1])
                        : singleDirection;
            Dir inSide = i > 0 ? DirUtil.FromOffset(cells[i - 1] - cells[i]) : outSide.Opposite();
            specs.Add(new TileSpec { cell = cells[i], inSide = inSide, outSide = outSide });
        }

        TileSpec first = specs[0];
        for (int i = 0; i < 4; i++)
        {
            Dir side = (Dir)i;
            if (side == first.outSide || !PointsInto(first.cell + side.Offset(), side.Opposite())) continue;
            first.inSide = side;
            specs[0] = first;
            break;
        }
        return specs;
    }

    public class LinePlan
    {
        public readonly List<TileSpec> NewTiles = new List<TileSpec>();
        public ConveyorTile StartJoin;
        public Dir StartJoinOut;
        public ConveyorTile EndJoin;
        public Dir EndJoinIn;
        public string Problem = "";
        public bool Valid => Problem == "";
    }

    public static LinePlan PlanDrag(List<TileSpec> path)
    {
        var plan = new LinePlan();
        FactoryGrid grid = FactoryGrid.Instance;
        for (int i = 0; i < path.Count; i++)
        {
            TileSpec spec = path[i];
            Component occupant = grid.GetOccupant(spec.cell);
            if (occupant == null)
            {
                if (!grid.IsBuildable(spec.cell)) { plan.Problem = "That's outside the factory"; return plan; }
                plan.NewTiles.Add(spec);
                continue;
            }

            if (occupant is ConveyorTile tile && path.Count > 1 && tile.Machine == null)
            {
                if (i == 0 && tile.IsLastOfLine && spec.outSide != tile.InSide)
                {
                    plan.StartJoin = tile;
                    plan.StartJoinOut = spec.outSide;
                    continue;
                }
                if (i == path.Count - 1 && tile.IsFirstOfLine && spec.inSide != tile.OutSide && tile != plan.StartJoin)
                {
                    plan.EndJoin = tile;
                    plan.EndJoinIn = spec.inSide;
                    continue;
                }
            }

            plan.Problem = occupant is ConveyorTile t2
                ? (t2.IsFirstOfLine || t2.IsLastOfLine ? "Join a belt at its end: start on its last piece, or end on its first piece" : "That's the middle of a conveyor belt")
                : "Something is in the way";
            return plan;
        }
        if (plan.NewTiles.Count == 0) plan.Problem = "Nothing new to build there";
        return plan;
    }

    public ConveyorLine BuildPlan(LinePlan plan)
    {
        if (plan.StartJoin != null) plan.StartJoin.SetSides(plan.StartJoin.InSide, plan.StartJoinOut);
        if (plan.EndJoin != null) plan.EndJoin.SetSides(plan.EndJoinIn, plan.EndJoin.OutSide);
        return BuildLine(plan.NewTiles);
    }

    private static bool PointsInto(Vector2Int cell, Dir towards)
    {
        Component occupant = FactoryGrid.Instance.GetOccupant(cell);
        if (occupant is ConveyorTile t) return t.Machine != null ? t.Machine.CanOutputTo(towards) : t.OutSide == towards;
        if (occupant is AutoBoxer boxer) return boxer.Facing == towards;
        return false;
    }
}
