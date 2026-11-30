using UnityEngine;

// The little house a belt machine (splitter, merger) stands on: it floats on the cards and has a door on every side.
// A door opens when a cup comes in through it or the machine sends a cup out of it, or when a cup on the belt just
// outside is near; it closes again when no cup is near. Each door has its own Animator (states Closed and Open,
// switched by its "Open" bool); this script only decides which doors should be open.
[RequireComponent(typeof(ConveyorMachine))]
public class MachineHouse : MonoBehaviour
{
    [Tooltip("Bobs up and down with the cards under it.")]
    [SerializeField] private Transform floatingPart;
    [Tooltip("The four doors' Animators.")]
    [SerializeField] private Animator[] doors;
    [Tooltip("A door opens when a cup on the next belt is this close to it (from the cup's edge).")]
    [SerializeField] private float nearDistance = 0.8f;

    private ConveyorMachine machine;
    private Vector3[] outward;   // each door's side, in the machine's own space
    private bool[] isOpen;
    private Vector3 floatRest;

    void Awake()
    {
        machine = GetComponent<ConveyorMachine>();
        if (floatingPart != null) floatRest = floatingPart.localPosition;
        outward = new Vector3[doors.Length];
        isOpen = new bool[doors.Length];
        for (int i = 0; i < doors.Length; i++)
        {
            Renderer r = doors[i].GetComponentInChildren<Renderer>();
            Vector3 middle = transform.InverseTransformPoint(r != null ? r.bounds.center : doors[i].transform.position);
            outward[i] = Flat(middle).normalized;
        }
    }

    void Update()
    {
        if (ConveyorSystem.Instance == null || FactoryGrid.Instance == null) return;   // (while the scene unloads)
        if (floatingPart != null) floatingPart.localPosition = floatRest + Vector3.up * ConveyorSystem.Instance.Wobble(transform.position);
        ConveyorTile tile = machine.Tile;
        if (tile == null) return;

        // Faster belts get faster doors, so a door is open before the cup gets there
        float speed = tile.Line != null ? tile.Line.Speed : 0f;
        float doorSpeed = Mathf.Max(1f, speed / ConveyorSystem.Instance.BaseSpeed * 0.6f);
        for (int i = 0; i < doors.Length; i++)
        {
            bool open = ShouldOpen(tile, SideOf(i));
            doors[i].speed = doorSpeed;
            doors[i].SetBool("Open", open);
            if (open != isOpen[i])
            {
                isOpen[i] = open;
                FactoryAudio.Play(open ? FactoryAudio.Sound.DoorOpen : FactoryAudio.Sound.DoorClose, doors[i].transform.position);
            }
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
