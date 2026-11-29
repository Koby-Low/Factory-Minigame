// Sends boxes out of up to three sides (forward, left, right), taking turns between the connected ones.
// Looks like the Cheshire Cat standing over a little house with a door on every side (MachineHouse opens them).
public class Splitter : ConveyorMachine
{
    public override string GroupName => "Splitters";
    public override bool CanOutputTo(Dir side) => side == Forward || side == Left || side == Right;

    public override Dir? ChooseExit(ConveyorItem item) => PickExit(ConnectedExits(Forward, Left, Right), item);

    public override string Status
    {
        get
        {
            int exits = ConnectedExits(Forward, Left, Right).Count;
            return exits == 0 ? "No exits connected: connect a belt to the front, left or right." : $"{exits} exit(s) connected";
        }
    }
}
