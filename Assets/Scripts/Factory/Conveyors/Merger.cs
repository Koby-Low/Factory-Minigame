// Takes boxes in from the back, left and right, and sends them all out of the front. The opposite of a splitter.
public class Merger : ConveyorMachine
{
    public override string GroupName => "Mergers";
    public override bool AcceptsFrom(Dir side) => side != Forward;

    public override Dir? ChooseExit(ConveyorItem item) => Forward;
}
