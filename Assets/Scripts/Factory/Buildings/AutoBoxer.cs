using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Placed on a teapot's bin (where the hats land). A teacup waits on its saucer under the spout; the teapot sends
// its next hat into that cup, and the filled cup then flies in an arc onto the conveyor on the side the boxer faces.
// A new cup appears on the saucer a moment later (faster with the Boxing speed upgrade).
public class AutoBoxer : GridBuilding
{
    [SerializeField] private Box boxPrefab;
    [Tooltip("Seconds before a new teacup appears on the saucer, before upgrades.")]
    [SerializeField] private float baseBoxTime = 3f;
    [Tooltip("Seconds before a new teacup appears, with every Boxing speed upgrade.")]
    [SerializeField] private float fastestBoxTime = 0.1f;
    [Tooltip("Height of the saucer top, where the cup stands.")]
    [SerializeField] private float saucerHeight = 0.1f;
    [SerializeField] private float flightTime = 0.7f;
    [SerializeField] private float flightHeight = 1.6f;

    public FactoryChute Chute { get; private set; }
    public int Boxed { get; private set; }

    private Box cup;                // waiting on the saucer
    private bool hatOnTheWay;       // the teapot is sending a hat into the cup
    private Box flyingCup;
    private float refillTimer;
    // Toys that were lying in the bin when the boxer was placed: they go into cups first
    private readonly Queue<(ToyDefinition toy, ToyQuality quality)> pending = new Queue<(ToyDefinition, ToyQuality)>();

    private const int SpeedLevels = 6;
    private float BoxTime => BoxTimeAt(UpgradeLevel(0));
    private float BoxTimeAt(int level) => Upgrade.Curve(baseBoxTime, fastestBoxTime, level, SpeedLevels);
    // The filled cup flies faster when the boxer is upgraded, so it keeps up
    private float FlightTime => flightTime * Mathf.Clamp(BoxTime / baseBoxTime, 0.35f, 1f);

    // The teapot may send a hat
    public bool CanTake => cup != null && !cup.IsFilled && !cup.IsCatching && !hatOnTheWay && pending.Count == 0;

    public override string GroupName => "Automatic boxers";

    protected override List<Upgrade> CreateUpgrades() => new List<Upgrade>
    {
        new Upgrade("Boxing speed", SpeedLevels, 120f, 1.7f, level => $"a new teacup {BoxTimeAt(level):0.0#} s after the last one leaves"),
    };

    public override string Status
    {
        get
        {
            bool connected = OutputTile() != null;
            string state = cup == null ? $"New teacup in {Mathf.Max(0f, BoxTime - refillTimer):0.0} s"
                         : cup.IsFilled ? (connected ? "Teacup filled, waiting for room on the belt" : "Teacup filled")
                         : "Teacup ready for a toy";
            return (connected ? "Output connected" : "Connect a conveyor to its output (the arrow)") + $"\n{state}\nBoxed: {Boxed}";
        }
    }

    // Can only go where a teapot's bin is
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
                if (toy != null) pending.Enqueue((toy.Definition, toy.Quality));
                Destroy(toyObject);
            }
            chute.Bin.SetReplaced(true);
        }
        Place(chute.OutputCell, facing);
        if (cup == null) SpawnCup();
    }

    // The teapot sends this hat into the waiting cup
    public void Take(FactoryChute chute, ToyDefinition toy, ToyQuality quality)
    {
        Transform spout = chute.Spout;
        Box target = cup;
        GameObject hat = chute.CreateToy(toy, quality, spout != null ? spout.position : target.ContentsPoint, Quaternion.identity);
        if (hat == null) return;
        if (spout == null) { target.PutInDirectly(hat); return; }

        hatOnTheWay = true;
        chute.PlayPour();
        SpoutLaunch.IntoTarget(hat, spout, () => target != null ? target.ContentsPoint : hat.transform.position, arrived =>
        {
            hatOnTheWay = false;
            if (target != null && !target.IsFilled && target == cup)
            {
                target.PutInDirectly(arrived);
                MagicFx.Burst(target.ContentsPoint, 12, 0.3f, 1f);
            }
            else if (Chute != null) { Destroy(arrived); Chute.SpawnToy(toy, quality); }   // the cup went away: back out of the spout
            else Destroy(arrived);
        }, chute.Tempo);
    }

    // Moves it onto another teapot's bin, facing a new way
    public void MoveToChute(FactoryChute chute, Dir facing)
    {
        if (chute == Chute) { MoveTo(Cell, facing); return; }
        Detach();
        AttachTo(chute, facing);
    }

    // Its teapot was moved: go along to the new bin cell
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

    // ---------- Teacups ----------

    private void SpawnCup()
    {
        if (boxPrefab == null) return;
        cup = Instantiate(boxPrefab, transform.position + Vector3.up * saucerHeight, transform.rotation, transform);
        cup.Locked = true;
        if (cup.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
        if (BoxPile.Instance != null) BoxPile.Instance.ApplyTier(cup);
        StartCoroutine(PopIn(cup));
        MagicFx.Burst(cup.transform.position + Vector3.up * 0.4f, 10, 0.4f, 0.8f);
    }

    // The cup's look grows in (its colliders keep their size, so it measures itself right)
    private static IEnumerator PopIn(Box box)
    {
        Transform visual = box.transform.Find("Visual");
        if (visual == null) yield break;
        Vector3 full = visual.localScale;
        for (float time = 0f; time < 0.3f && visual != null; time += Time.deltaTime)
        {
            float t = time / 0.3f;
            visual.localScale = full * (1f + 0.15f * Mathf.Sin(t * Mathf.PI)) * t;   // a little overshoot
            yield return null;
        }
        if (visual != null) visual.localScale = full;
    }

    void Update()
    {
        if (cup == null)
        {
            refillTimer += Time.deltaTime;
            if (refillTimer >= BoxTime) { refillTimer = 0f; SpawnCup(); }
        }

        // Toys from the bin (when it was placed) go into cups first, coming out of the spout like any other
        if (cup != null && pending.Count > 0 && !cup.IsFilled && !cup.IsCatching && !hatOnTheWay && Chute != null)
        {
            var (toy, quality) = pending.Dequeue();
            if (toy != null) Take(Chute, toy, quality);
        }

        // A filled cup flies onto the belt when there's room (one cup in the air at a time)
        if (cup != null && cup.IsFilled && !cup.IsCatching && flyingCup == null)
        {
            ConveyorTile tile = OutputTile();
            if (tile != null)
            {
                ConveyorItem item = ConveyorItem.For(cup.gameObject);
                if (tile.HasRoomAtEntry(item.Length, item.Length * 0.5f)) StartCoroutine(Fly(cup, tile));
            }
        }
    }

    private IEnumerator Fly(Box flying, ConveyorTile tile)
    {
        cup = null;
        refillTimer = 0f;
        flyingCup = flying;
        flying.transform.SetParent(null, true);
        ParticleSystem trail = MagicFx.Trail(flying.transform, 30f);

        ConveyorItem item = ConveyorItem.For(flying.gameObject);
        Dir entry = Facing.Opposite();
        Vector3 start = flying.transform.position;
        Quaternion startRotation = flying.transform.rotation;
        Quaternion endRotation = Quaternion.LookRotation(Facing.ToVector3(), Vector3.up);
        float duration = FlightTime;
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            if (flying == null) yield break;
            float t = time / duration;
            Vector3 end = tile != null ? tile.EdgePoint(entry) + Facing.ToVector3() * (item.Length * 0.5f) : start;
            Vector3 p = Vector3.Lerp(start, end, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * flightHeight);
            flying.transform.SetPositionAndRotation(p, Quaternion.Slerp(startRotation, endRotation, t) * Quaternion.Euler(0f, 360f * t, 0f));
            yield return null;
        }

        // Onto the cards (if the belt filled up meanwhile, wait just above it)
        while (flying != null)
        {
            if (tile == null) { flying.Locked = false; if (flying.TryGetComponent(out Rigidbody rb)) rb.isKinematic = false; break; }
            if (tile.TryInsert(item, entry, item.Length * 0.5f))
            {
                flying.Locked = false;
                Boxed++;
                MagicFx.Burst(flying.transform.position + Vector3.up * 0.2f, 16, 0.5f, 1.2f);
                break;
            }
            yield return null;
        }
        MagicFx.StopAndForget(trail);
        flyingCup = null;
    }

    protected override void OnRemoved()
    {
        FactoryChute chute = Chute;
        Detach();
        // A filled cup that hasn't left yet gives its toy back to the bin; a cup in the air just drops
        if (cup != null)
        {
            if (cup.IsFilled && chute != null && cup.ContentsToy != null) chute.SpawnToy(cup.ContentsToy, cup.ContentsQuality);
            Destroy(cup.gameObject);
        }
        if (flyingCup != null)
        {
            flyingCup.Locked = false;
            if (flyingCup.TryGetComponent(out Rigidbody rb)) rb.isKinematic = false;
        }
        if (chute != null) foreach (var (toy, quality) in pending) chute.SpawnToy(toy, quality);
    }
}
