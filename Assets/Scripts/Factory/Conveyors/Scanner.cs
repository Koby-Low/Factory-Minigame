// Checks the toy in every box that passes and stamps the box: good, golden, reduced or damaged.
// It only looks at the toy, not at whether the box itself is damaged. It doesn't sort anything.
public class Scanner : ConveyorMachine
{
    public override string GroupName => "Scanners";
    public int Scanned { get; private set; }

    public override void OnItemAtCenter(ConveyorItem item)
    {
        Box box = item.Box;
        if (box == null || box.ContentsToy == null) return;   // nothing to scan in an empty box

        switch (box.ContentsQuality)
        {
            case ToyQuality.Golden: box.SetStamp(BoxStamp.Golden); break;
            case ToyQuality.Reduced: box.SetStamp(BoxStamp.Reduced); break;
            case ToyQuality.Damaged: box.SetStamp(BoxStamp.Damaged); break;
            default: box.SetStamp(BoxStamp.Good); break;
        }
        Scanned++;
    }

    public override string Status => $"Boxes scanned: {Scanned}";
}
