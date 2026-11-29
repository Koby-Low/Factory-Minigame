using UnityEngine;

// A box riding on the conveyors. Added automatically when a box is put on a belt.
// While it's on a belt it's moved by the conveyor (no physics); taking it off makes it a normal physics object again.
public class ConveyorItem : MonoBehaviour
{
    public ConveyorTile Tile { get; set; }
    // Distance travelled along the current tile, 0 = entry edge, tile length = exit edge
    public float Progress { get; set; }
    public Dir EntrySide { get; set; }
    public Dir ExitSide { get; set; }
    // Machines decide which way an item leaves when it reaches the middle of the tile
    public bool ExitDecided { get; set; }
    public bool PassedCenter { get; set; }
    public int LastMovedFrame { get; set; } = -1;

    public Box Box { get; private set; }
    public bool OnBelt => Tile != null;

    private Rigidbody rb;
    private const float FallbackLength = 1.3f;

    void Awake()
    {
        Box = GetComponent<Box>();
        rb = GetComponent<Rigidbody>();
    }

    public static ConveyorItem For(GameObject go)
    {
        var item = go.GetComponent<ConveyorItem>();
        return item != null ? item : go.AddComponent<ConveyorItem>();
    }

    // Length along the belt (the box's footprint)
    public float Length
    {
        get
        {
            if (Box != null && Box.HalfExtentsXZ.x > 0.01f)
                return Mathf.Max(Box.HalfExtentsXZ.x, Box.HalfExtentsXZ.y) * 2f;
            return FallbackLength;
        }
    }

    private float BottomOffset => Box != null && Box.BottomOffset > 0.001f ? Box.BottomOffset : 0f;

    // Called when it goes onto a belt
    public void OnPutOnBelt()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.None;
        }
        transform.SetParent(null, true);
        if (Box != null) Box.CloseEmpty();
    }

    // Called when it leaves the belts. makePhysical: falls and collides again (taken off, line removed, ...)
    public void OnTakenOff(bool makePhysical)
    {
        Tile = null;
        ExitDecided = false;
        PassedCenter = false;
        if (makePhysical && rb != null) rb.isKinematic = false;
    }

    // Puts it on the belt surface at a point, facing the way it's moving
    public void SetPose(Vector3 beltPoint, Vector3 direction, float dt)
    {
        Vector3 position = beltPoint + Vector3.up * BottomOffset;
        if (ConveyorSystem.Instance != null) position.y += ConveyorSystem.Instance.Wobble(beltPoint);   // bobs with the card under it
        Quaternion rotation = transform.rotation;
        if (direction.sqrMagnitude > 1e-6f)
        {
            Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
            rotation = dt > 0f ? Quaternion.RotateTowards(transform.rotation, target, 360f * dt) : target;
        }
        transform.SetPositionAndRotation(position, rotation);
    }
}
