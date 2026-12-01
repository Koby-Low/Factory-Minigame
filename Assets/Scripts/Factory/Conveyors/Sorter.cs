using System.Collections.Generic;
using UnityEngine;

// Checks the hat in every teacup that passes, stamps the cup (good, golden, reduced or damaged) and sends it to one of
// its exits (forward, left, right). Per exit you choose which kinds of cup go there (click the sorter to open its
// settings); if several exits take a kind, they take turns. A reduced hat that went through a sorter doesn't make
// customers unhappy, because its cup is stamped "reduced".
// Looks like a hypnotising spiral just above the cards that keeps turning: each cup hops up onto it,
// stays in the middle for scanTime while it spins round once, and hops back down onto the cards towards its exit.
// The scan takes the same time however fast the belts are (and can't be upgraded), so a busy line needs a splitter
// and several sorters or it backs up.
public class Sorter : ConveyorMachine
{
    public enum Kind { Good = 0, Reduced = 1, Damaged = 2 }
    public static readonly string[] KindNames = { "Good", "Reduced", "Damaged" };

    [SerializeField] private Transform spiral;
    [Tooltip("Height of the spiral's top (its middle) above the spiral transform.")]
    [SerializeField] private float spiralTop = 0.1f;
    [SerializeField] private float spinSpeed = 100f;
    [SerializeField] private float hopHeight = 0.5f;
    [Tooltip("Seconds each cup stays on the spiral being checked, whatever the belt speed.")]
    [SerializeField] private float scanTime = 1.5f;
    [Tooltip("Distance along the belt from the spiral's middle (negative = before it) where a cup hops on, lands on the spiral, leaves its middle, and lands back on the cards.")]
    [SerializeField] private float hopOnStart = -1.7f, hopOnEnd = -0.3f, hopOffStart = 0.3f, hopOffEnd = 1.2f;

    // rules[exit, kind]: exit 0 = forward, 1 = left, 2 = right
    private readonly bool[,] rules = { { true, true, true }, { true, true, true }, { true, true, true } };

    public override string GroupName => "Sorters";
    public int Sorted { get; private set; }
    public string Blocked { get; private set; } = "";

    private ConveyorItem scanning;   // the cup waiting on the spiral
    private float scanStarted;
    private bool stamped;            // the waiting cup has been checked (it may still wait for a free exit)

    // ---------- Rules (the toggles in the sorter's menu) ----------

    public Dir ExitDir(int exit) => exit == 0 ? Forward : exit == 1 ? Left : Right;
    public static string ExitName(int exit) => exit == 0 ? "Front exit" : exit == 1 ? "Left exit" : "Right exit";
    public bool IsExitConnected(int exit) => Tile.HasOutput(ExitDir(exit));
    public bool GetRule(int exit, Kind kind) => rules[exit, (int)kind];
    public void SetRule(int exit, Kind kind, bool on) => rules[exit, (int)kind] = on;

    public static Kind KindOf(Box box)
    {
        if (box == null) return Kind.Good;
        switch (box.Stamp)
        {
            case BoxStamp.Reduced: return Kind.Reduced;
            case BoxStamp.Damaged: return Kind.Damaged;
            default: return Kind.Good;   // good, golden, or an empty cup
        }
    }

    public override bool CanOutputTo(Dir side) => side == Forward || side == Left || side == Right;

    public override string Status =>
        (string.IsNullOrEmpty(Blocked) ? "Sorting" : Blocked) + $"\nChecks a teacup every {scanTime:0.#} s\nSorted: {Sorted}";

    // ---------- Sorting ----------

    // A cup in the middle waits there until it's been checked for scanTime, then goes to an exit that takes its kind
    public override Dir? ChooseExit(ConveyorItem item)
    {
        if (scanning != item) { scanning = item; scanStarted = Time.time; stamped = false; return null; }
        if (Time.time - scanStarted < scanTime) return null;
        if (!stamped) { Stamp(item.Box); stamped = true; }

        Kind kind = KindOf(item.Box);
        var candidates = new List<Dir>();
        for (int exit = 0; exit < 3; exit++)
            if (rules[exit, (int)kind] && IsExitConnected(exit)) candidates.Add(ExitDir(exit));
        Blocked = candidates.Count == 0 ? $"No connected exit takes {KindNames[(int)kind]} cups!" : "";

        Dir? exitSide = PickExit(candidates, item);
        if (exitSide.HasValue) { scanning = null; Sorted++; }
        return exitSide;   // null: no exit takes it, so it keeps waiting on the spiral
    }

    private static void Stamp(Box box)
    {
        if (box == null) return;
        MagicFx.Burst(box.transform.position + Vector3.up * 0.4f, 10, 0.4f, 0.8f);
        if (box.ContentsToy == null) return;   // nothing to check in an empty cup

        switch (box.ContentsQuality)
        {
            case ToyQuality.Golden: box.SetStamp(BoxStamp.Golden); break;
            case ToyQuality.Reduced: box.SetStamp(BoxStamp.Reduced); break;
            case ToyQuality.Damaged: box.SetStamp(BoxStamp.Damaged); break;
            default: box.SetStamp(BoxStamp.Good); break;
        }
    }

    // ---------- Looks ----------

    void Update()
    {
        if (spiral != null) spiral.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
    }

    // After the belts have moved the cups: the ones coming up to the spiral (from the belt before it, too) hop onto it,
    // spin, and hop off again towards their exit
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
        Vector3 onBelt = beltPoint + Vector3.up * bottom;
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
            // On the spiral: one turn while it's checked in the middle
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
