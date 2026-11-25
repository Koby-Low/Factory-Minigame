using System.Collections.Generic;

// Sends boxes to its exits (forward, left, right) by the scanner's stamp. Per exit you choose which kinds of box
// go there (click the sorter to open its settings). Boxes without a stamp count as good, so without a scanner
// before it, a sorter works like a splitter. If several exits take a kind, they take turns.
public class Sorter : ConveyorMachine
{
    public enum Kind { Good = 0, Reduced = 1, Damaged = 2 }
    public static readonly string[] KindNames = { "Good", "Reduced", "Damaged" };

    // rules[exit, kind]: exit 0 = forward, 1 = left, 2 = right
    private readonly bool[,] rules = { { true, true, true }, { true, true, true }, { true, true, true } };

    public override string GroupName => "Sorters";
    public string Blocked { get; private set; } = "";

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
            default: return Kind.Good;   // good, golden, or no stamp
        }
    }

    public override bool CanOutputTo(Dir side) => side == Forward || side == Left || side == Right;

    public override Dir? ChooseExit(ConveyorItem item)
    {
        Kind kind = KindOf(item.Box);
        var candidates = new List<Dir>();
        for (int exit = 0; exit < 3; exit++)
        {
            if (rules[exit, (int)kind] && IsExitConnected(exit)) candidates.Add(ExitDir(exit));
        }

        Blocked = candidates.Count == 0 ? $"No connected exit takes {KindNames[(int)kind]} boxes!" : "";
        return PickExit(candidates, item);
    }

    public override string Status => string.IsNullOrEmpty(Blocked) ? "Sorting" : Blocked;
}
