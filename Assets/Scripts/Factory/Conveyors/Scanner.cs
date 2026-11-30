using UnityEngine;

// Checks the toy in every box that passes and stamps the box: good, golden, reduced or damaged.
// It only looks at the toy, not at whether the box itself is damaged. It doesn't sort anything.
// Looks like a hypnotising spiral that floats just above the cards and keeps turning: each cup hops up onto it,
// stays in the middle for scanTime while it spins round once and is stamped, and hops back down onto the cards on the
// far side. The scan takes the same time however fast the belts are (and can't be upgraded), so a fast line needs a
// splitter and several scanners or it backs up.
public class Scanner : ConveyorMachine
{
    [Tooltip("Bobs up and down with the cards under it.")]
    [SerializeField] private Transform floatingPart;
    [SerializeField] private Transform spiral;
    [Tooltip("Height of the spiral's top (its middle) above the spiral transform.")]
    [SerializeField] private float spiralTop = 0.1f;
    [SerializeField] private float spinSpeed = 100f;
    [SerializeField] private float hopHeight = 0.5f;
    [Tooltip("Seconds each cup stays on the spiral being scanned, whatever the belt speed.")]
    [SerializeField] private float scanTime = 1.5f;
    [Tooltip("Distance along the belt from the spiral's middle (negative = before it) where a cup hops on, lands on the spiral, leaves its middle, and lands back on the cards.")]
    [SerializeField] private float hopOnStart = -1.7f, hopOnEnd = -0.3f, hopOffStart = 0.3f, hopOffEnd = 1.2f;

    public override string GroupName => "Scanners";
    public int Scanned { get; private set; }

    private Vector3 floatRest;
    private ConveyorItem scanning;   // waiting in the middle
    private float scanStarted;

    void Awake()
    {
        if (floatingPart != null) floatRest = floatingPart.localPosition;
    }

    // A cup in the middle waits there until it's been scanned for scanTime, then goes on out of the front
    public override Dir? ChooseExit(ConveyorItem item)
    {
        if (scanning != item) { scanning = item; scanStarted = Time.time; return null; }
        if (Time.time - scanStarted < scanTime) return null;
        scanning = null;
        Stamp(item);
        return Forward;
    }

    private void Stamp(ConveyorItem item)
    {
        Box box = item.Box;
        if (box == null) return;
        MagicFx.Burst(box.transform.position + Vector3.up * 0.4f, 10, 0.4f, 0.8f);
        if (box.ContentsToy == null) return;   // nothing to scan in an empty cup

        switch (box.ContentsQuality)
        {
            case ToyQuality.Golden: box.SetStamp(BoxStamp.Golden); break;
            case ToyQuality.Reduced: box.SetStamp(BoxStamp.Reduced); break;
            case ToyQuality.Damaged: box.SetStamp(BoxStamp.Damaged); break;
            default: box.SetStamp(BoxStamp.Good); break;
        }
        Scanned++;
    }

    public override string Status => $"Scans a teacup every {scanTime:0.#} s\nBoxes scanned: {Scanned}";

    void Update()
    {
        if (spiral != null) spiral.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        if (floatingPart != null && ConveyorSystem.Instance != null)
            floatingPart.localPosition = floatRest + Vector3.up * ConveyorSystem.Instance.Wobble(transform.position);
    }

    // After the belts have moved the cups: the ones coming up to the spiral (from the belt before it, too) hop onto it,
    // spin, and hop off again
    void LateUpdate()
    {
        if (Tile == null || spiral == null || ConveyorSystem.Instance == null || FactoryGrid.Instance == null) return;
        foreach (ConveyorItem item in Tile.Items)
            if (item != null) Hop(Tile, item, item.Progress - Tile.Half);
        ConveyorTile before = FactoryGrid.Instance.Get<ConveyorTile>(Tile.Cell + Tile.InSide.Offset());
        if (before == null || before == Tile) return;
        foreach (ConveyorItem item in before.Items)
            if (item != null && item.ExitDecided && item.ExitSide == Tile.InSide.Opposite())
                Hop(before, item, item.Progress - before.Length - Tile.Half);
    }

    // along: the cup's distance along the belt from the spiral's middle (negative = still coming)
    private void Hop(ConveyorTile tile, ConveyorItem item, float along)
    {
        if (along <= hopOnStart || along >= hopOffEnd) return;

        // Where the belt has it (as ConveyorItem.SetPose puts it), and where it sits on the spiral
        Vector3 top = spiral.position + Vector3.up * spiralTop;
        Vector3 beltPoint = tile.PathPoint(item, out Vector3 direction);
        float bottom = item.Box != null ? item.Box.BottomOffset : 0f;
        Vector3 onBelt = beltPoint + Vector3.up * (bottom + ConveyorSystem.Instance.Wobble(beltPoint));
        Vector3 onSpiral = new Vector3(top.x, top.y + bottom, top.z);
        Quaternion facing = direction.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(direction, Vector3.up) : item.transform.rotation;

        Vector3 position;
        float spin = 0f;
        if (along < hopOnEnd)
        {
            float s = Smooth((along - hopOnStart) / (hopOnEnd - hopOnStart));
            position = Vector3.Lerp(onBelt, onSpiral, s) + Vector3.up * Mathf.Sin(s * Mathf.PI) * hopHeight;
        }
        else if (along <= hopOffStart)
        {
            // On the spiral: one turn while it's scanned in the middle
            position = onSpiral;
            if (item == scanning) spin = 360f * Smooth((Time.time - scanStarted) / scanTime);
            else if (item.ExitDecided && along >= 0f) spin = 360f;
        }
        else
        {
            float s = Smooth((along - hopOffStart) / (hopOffEnd - hopOffStart));
            position = Vector3.Lerp(onSpiral, onBelt, s) + Vector3.up * Mathf.Sin(s * Mathf.PI) * hopHeight;
            spin = 360f;
        }
        item.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, spin, 0f) * facing);
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
