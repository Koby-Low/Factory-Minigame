using System.Collections.Generic;
using UnityEngine;

// Placed where a chute drops its toys (instead of the bin). Puts every toy in a box and sends the box out of
// the side it faces, onto a conveyor.
public class AutoBoxer : GridBuilding
{
    [SerializeField] private Box boxPrefab;
    [SerializeField] private float baseBoxTime = 3f;
    [Tooltip("How many toys can wait inside.")]
    [SerializeField] private int capacity = 3;

    public FactoryChute Chute { get; private set; }
    public bool CanTake => waiting.Count < capacity;
    public int Boxed { get; private set; }

    private readonly Queue<(ToyDefinition toy, ToyQuality quality)> waiting = new Queue<(ToyDefinition, ToyQuality)>();
    private float timer;

    private float BoxTime => baseBoxTime * Mathf.Pow(0.8f, UpgradeLevel(0));

    public override string GroupName => "Automatic boxers";

    protected override List<Upgrade> CreateUpgrades() => new List<Upgrade>
    {
        new Upgrade("Boxing speed", 6, 120f, 1.7f, level => $"{baseBoxTime * Mathf.Pow(0.8f, level):0.0} s per box"),
    };

    public override string Status
    {
        get
        {
            bool connected = OutputTile() != null;
            return (connected ? "Output connected" : "Connect a conveyor to its output (the arrow)") + $"\nToys waiting: {waiting.Count}/{capacity}\nBoxed: {Boxed}";
        }
    }

    // Can only go where a chute's bin is
    public static FactoryChute ChuteAt(Vector2Int cell)
    {
        ChuteBin bin = FactoryGrid.Instance.Get<ChuteBin>(cell);
        return bin != null && bin.Chute != null && bin.Chute.Boxer == null ? bin.Chute : null;
    }

    public void AttachTo(FactoryChute chute, Dir facing)
    {
        Chute = chute;
        chute.Boxer = this;

        // Toys already lying in the bin go in first
        if (chute.Bin != null)
        {
            foreach (GameObject toyObject in chute.Bin.GetToys())
            {
                Toy toy = toyObject.GetComponent<Toy>();
                if (toy != null && waiting.Count < capacity) waiting.Enqueue((toy.Definition, toy.Quality));
                Destroy(toyObject);
            }
            chute.Bin.SetReplaced(true);
        }
        Place(chute.OutputCell, facing);
    }

    public void Take(ToyDefinition toy, ToyQuality quality) => waiting.Enqueue((toy, quality));

    // Moves it onto another chute's bin, facing a new way
    public void MoveToChute(FactoryChute chute, Dir facing)
    {
        if (chute == Chute) { MoveTo(Cell, facing); return; }
        Detach();
        AttachTo(chute, facing);
    }

    // Its chute was moved: go along to the new bin cell
    public void FollowChute()
    {
        if (Chute != null) SetCell(Chute.OutputCell, Facing);
    }

    private void Detach()
    {
        FactoryGrid.Instance.Release(Cell, this);
        if (Chute == null) return;
        Chute.Boxer = null;
        if (Chute.Bin != null) Chute.Bin.SetReplaced(false);
        Chute = null;
    }

    private ConveyorTile OutputTile()
    {
        ConveyorTile tile = FactoryGrid.Instance.Get<ConveyorTile>(Cell + Facing.Offset());
        return tile != null && tile.AcceptsFrom(Facing.Opposite()) ? tile : null;
    }

    void Update()
    {
        if (waiting.Count == 0) { timer = 0f; return; }
        timer += Time.deltaTime;
        if (timer < BoxTime) return;

        ConveyorTile tile = OutputTile();
        if (tile == null || boxPrefab == null) return;

        // Room at the start of the belt?
        float length = 1.3f;
        if (!tile.HasRoomAtEntry(length, length * 0.5f)) return;

        var (toy, quality) = waiting.Dequeue();
        Vector3 spawn = FactoryGrid.Instance.CellCenter(Cell) + Vector3.up * 1f;
        Box box = Instantiate(boxPrefab, spawn, Facing.ToRotation());
        if (BoxPile.Instance != null) BoxPile.Instance.ApplyTier(box);
        box.FillInstantly(toy, quality);

        ConveyorItem item = ConveyorItem.For(box.gameObject);
        if (!tile.TryInsert(item, Facing.Opposite(), item.Length * 0.5f))
        {
            Destroy(box.gameObject);
            waiting.Enqueue((toy, quality));   // try again later
            return;
        }
        Boxed++;
        timer = 0f;
    }

    protected override void OnRemoved()
    {
        FactoryChute chute = Chute;
        Detach();
        // Toys still waiting come back out into the bin
        if (chute != null) foreach (var (toy, quality) in waiting) chute.SpawnToy(toy, quality);
    }
}
