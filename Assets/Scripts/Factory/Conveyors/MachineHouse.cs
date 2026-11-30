using UnityEngine;

// The little house a belt machine (splitter, merger) stands on: it floats on the cards and has a door on every side.
// A door opens when a cup comes in through it or the machine sends a cup out of it, or when a cup on the belt just
// outside is near; it closes again when no cup is near.
[RequireComponent(typeof(ConveyorMachine))]
public class MachineHouse : MonoBehaviour
{
    [Tooltip("Bobs up and down with the cards under it.")]
    [SerializeField] private Transform floatingPart;
    [Tooltip("The four doors, each turning on its hinge (the transform's position).")]
    [SerializeField] private Transform[] doors;
    [SerializeField] private float openAngle = 110f;
    [SerializeField] private float openTime = 0.3f;
    [Tooltip("A door opens when a cup on the next belt is this close to it (from the cup's edge).")]
    [SerializeField] private float nearDistance = 0.8f;

    private ConveyorMachine machine;
    private Quaternion[] closedRotations;
    private Vector3[] outward;    // each door's side, in the machine's own space
    private float[] swing;        // +1 or -1: the way that turns the door outwards
    private float[] openAmount;   // 0 = closed, 1 = open
    private bool[] isOpen;        // what each door was last told (a sound when it changes)
    private Vector3 floatRest;

    void Awake()
    {
        machine = GetComponent<ConveyorMachine>();
        if (floatingPart != null) floatRest = floatingPart.localPosition;
        int n = doors != null ? doors.Length : 0;
        closedRotations = new Quaternion[n];
        outward = new Vector3[n];
        swing = new float[n];
        openAmount = new float[n];
        isOpen = new bool[n];
        for (int i = 0; i < n; i++)
        {
            Transform door = doors[i];
            if (door == null) continue;
            closedRotations[i] = door.localRotation;
            Renderer r = door.GetComponent<Renderer>();
            Vector3 middle = transform.InverseTransformPoint(r != null ? r.bounds.center : door.position);
            Vector3 hinge = transform.InverseTransformPoint(door.position);
            outward[i] = Flat(middle).normalized;
            // Turning from "hinge to middle of the door" towards "outwards" opens it
            swing[i] = Mathf.Sign(Vector3.Cross(Flat(middle - hinge), outward[i]).y);
        }
    }

    void Update()
    {
        if (ConveyorSystem.Instance == null || FactoryGrid.Instance == null) return;   // (while the scene unloads)
        if (floatingPart != null) floatingPart.localPosition = floatRest + Vector3.up * ConveyorSystem.Instance.Wobble(transform.position);
        ConveyorTile tile = machine.Tile;
        if (doors == null || tile == null) return;

        // Faster belts get faster doors, so a door is open before the cup gets there
        float speed = tile.Line != null ? tile.Line.Speed : 0f;
        float rate = Mathf.Max(1f / openTime, speed / 0.5f);
        for (int i = 0; i < doors.Length; i++)
        {
            Transform door = doors[i];
            if (door == null) continue;
            bool open = ShouldOpen(tile, SideOf(i));
            if (open != isOpen[i])
            {
                isOpen[i] = open;
                Renderer r = door.GetComponent<Renderer>();
                FactoryAudio.Play(open ? FactoryAudio.Sound.DoorOpen : FactoryAudio.Sound.DoorClose, r != null ? r.bounds.center : door.position);
            }
            openAmount[i] = Mathf.MoveTowards(openAmount[i], open ? 1f : 0f, rate * Time.deltaTime);
            float t = openAmount[i];
            float eased = t * t * (3f - 2f * t);
            Vector3 axis = door.parent != null ? door.parent.InverseTransformDirection(transform.up) : Vector3.up;
            door.localRotation = Quaternion.AngleAxis(swing[i] * openAngle * eased, axis) * closedRotations[i];
        }
    }

    // Which grid side a door is on now (the machine turns with its belt)
    private Dir SideOf(int door)
    {
        Vector3 world = transform.TransformDirection(outward[door]);
        Dir best = Dir.North;
        float bestDot = float.NegativeInfinity;
        for (int i = 0; i < 4; i++)
        {
            float dot = Vector3.Dot(world, ((Dir)i).ToVector3());
            if (dot > bestDot) { bestDot = dot; best = (Dir)i; }
        }
        return best;
    }

    private bool ShouldOpen(ConveyorTile tile, Dir side)
    {
        // Cups inside the house: coming in through this door, or sent out of it
        foreach (ConveyorItem item in tile.Items)
        {
            if (item == null) continue;
            if (item.EntrySide == side && !item.PassedCenter) return true;
            if (item.ExitDecided && item.ExitSide == side) return true;
        }

        // Cups on the belt just outside this door, coming or going
        ConveyorTile next = FactoryGrid.Instance.Get<ConveyorTile>(tile.Cell + side.Offset());
        if (next == null || next == tile) return false;
        Vector3 doorway = Flat(tile.EdgePoint(side));
        foreach (ConveyorItem item in next.Items)
        {
            if (item == null) continue;
            if (Vector3.Distance(Flat(item.transform.position), doorway) < item.Length * 0.5f + nearDistance) return true;
        }
        return false;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
