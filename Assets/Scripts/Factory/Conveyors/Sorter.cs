using System.Collections.Generic;
using UnityEngine;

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

    private readonly bool[,] rules = { { true, true, true }, { true, true, true }, { true, true, true } };

    public override string GroupName => "Sorters";
    public int Sorted { get; private set; }
    public string Blocked { get; private set; } = "";

    private ConveyorItem scanning;
    private float scanStarted;
    private bool stamped;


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
            default: return Kind.Good;
        }
    }

    public override bool CanOutputTo(Dir side) => side == Forward || side == Left || side == Right;

    public override string Status =>
        (string.IsNullOrEmpty(Blocked) ? "Sorting" : Blocked) + $"\nChecks a teacup every {scanTime:0.#} s\nSorted: {Sorted}";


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
        return exitSide;
    }

    private static void Stamp(Box box)
    {
        if (box == null) return;
        MagicFx.Burst(box.transform.position + Vector3.up * 0.4f, 10, 0.4f, 0.8f);
        if (box.ContentsToy == null) return;

        switch (box.ContentsQuality)
        {
            case ToyQuality.Golden: box.SetStamp(BoxStamp.Golden); break;
            case ToyQuality.Reduced: box.SetStamp(BoxStamp.Reduced); break;
            case ToyQuality.Damaged: box.SetStamp(BoxStamp.Damaged); break;
            default: box.SetStamp(BoxStamp.Good); break;
        }
    }


    void Update()
    {
        if (spiral != null) spiral.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
    }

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

    private void Hop(ConveyorTile tile, ConveyorItem item, float along)
    {
        if (along <= hopOnStart || along >= hopOffEnd) return;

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
