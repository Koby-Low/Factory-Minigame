using UnityEngine;

// Checks the toy in every box that passes and stamps the box: good, golden, reduced or damaged.
// It only looks at the toy, not at whether the box itself is damaged. It doesn't sort anything.
// Looks like a hypnotising spiral that floats just above the cards and keeps turning: each cup hops up onto it,
// spins round once while it's scanned, and hops back down onto the cards on the far side.
public class Scanner : ConveyorMachine
{
    [Tooltip("Bobs up and down with the cards under it.")]
    [SerializeField] private Transform floatingPart;
    [SerializeField] private Transform spiral;
    [Tooltip("Height of the spiral's top (its middle) above the spiral transform.")]
    [SerializeField] private float spiralTop = 0.1f;
    [SerializeField] private float spinSpeed = 100f;
    [SerializeField] private float hopHeight = 0.5f;
    [Tooltip("How far over the tile (0 = entry edge, 1 = exit edge) a cup hops on, starts its spin, ends it, and lands.")]
    [SerializeField] private float hopOnStart = 0.02f, hopOnEnd = 0.3f, hopOffStart = 0.7f, hopOffEnd = 0.98f;

    public override string GroupName => "Scanners";
    public int Scanned { get; private set; }

    private Vector3 floatRest;

    void Awake()
    {
        if (floatingPart != null) floatRest = floatingPart.localPosition;
    }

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
        MagicFx.Burst(box.transform.position + Vector3.up * 0.4f, 10, 0.4f, 0.8f);
    }

    public override string Status => $"Boxes scanned: {Scanned}";

    void Update()
    {
        if (spiral != null) spiral.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        if (floatingPart != null && ConveyorSystem.Instance != null)
            floatingPart.localPosition = floatRest + Vector3.up * ConveyorSystem.Instance.Wobble(transform.position);
    }

    // After the belts have moved the cups: the ones on this tile hop onto the spiral and off again
    void LateUpdate()
    {
        if (Tile == null || spiral == null || ConveyorSystem.Instance == null) return;
        Vector3 top = spiral.position + Vector3.up * spiralTop;
        foreach (ConveyorItem item in Tile.Items)
        {
            if (item == null) continue;
            float u = item.Progress / Tile.Length;
            if (u <= hopOnStart || u >= hopOffEnd) continue;

            // Where the belt has it (as ConveyorItem.SetPose puts it), and where it sits on the spiral
            Vector3 beltPoint = Tile.PathPoint(item, out Vector3 direction);
            float bottom = item.Box != null ? item.Box.BottomOffset : 0f;
            Vector3 onBelt = beltPoint + Vector3.up * (bottom + ConveyorSystem.Instance.Wobble(beltPoint));
            Vector3 onSpiral = new Vector3(top.x, top.y + bottom, top.z);
            Quaternion facing = direction.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(direction, Vector3.up) : item.transform.rotation;

            Vector3 position;
            float spin = 0f;
            if (u < hopOnEnd)
            {
                float s = Smooth((u - hopOnStart) / (hopOnEnd - hopOnStart));
                position = Vector3.Lerp(onBelt, onSpiral, s) + Vector3.up * Mathf.Sin(s * Mathf.PI) * hopHeight;
            }
            else if (u <= hopOffStart)
            {
                position = onSpiral;
                spin = 360f * Smooth((u - hopOnEnd) / (hopOffStart - hopOnEnd));
            }
            else
            {
                float s = Smooth((u - hopOffStart) / (hopOffEnd - hopOffStart));
                position = Vector3.Lerp(onSpiral, onBelt, s) + Vector3.up * Mathf.Sin(s * Mathf.PI) * hopHeight;
                spin = 360f;
            }
            item.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, spin, 0f) * facing);
        }
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
