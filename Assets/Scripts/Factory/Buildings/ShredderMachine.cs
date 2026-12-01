using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Destroys teacups and toys: no money, no effect on customer satisfaction.
// Three ways in: click it while carrying something, drop something into the trigger on top of it (OnTriggerEnter),
// or end a conveyor at it, so it shreds what the belt brings.
public class ShredderMachine : GridBuilding, IItemReceiver
{
    [SerializeField] private float baseShredTime = 1.5f;
    [Tooltip("Seconds per item with every Shred speed upgrade.")]
    [SerializeField] private float fastestShredTime = 0.1f;
    [Tooltip("How many boxes can wait inside.")]
    [SerializeField] private int capacity = 2;
    [Tooltip("Where shredded things sink into (the dark plane inside the tree).")]
    [SerializeField] private Transform mouth;

    public int Shredded { get; private set; }

    private readonly Queue<GameObject> queue = new Queue<GameObject>();
    private bool busy;

    private const int SpeedLevels = 5;
    private float ShredTime => ShredTimeAt(UpgradeLevel(0));
    private float ShredTimeAt(int level) => Upgrade.Curve(baseShredTime, fastestShredTime, level, SpeedLevels);

    public override string GroupName => "Shredders";

    protected override List<Upgrade> CreateUpgrades() => new List<Upgrade>
    {
        new Upgrade("Shred speed", SpeedLevels, 150f, 1.8f, level => $"{ShredTimeAt(level):0.00} s per item"),
    };

    public override string Status
    {
        get
        {
            bool fed = false;
            for (int i = 0; i < 4; i++)
            {
                Dir side = (Dir)i;
                if (FactoryGrid.Instance.GetOccupant(Cell + side.Offset()) is ConveyorTile t
                    && (t.Machine != null ? t.Machine.CanOutputTo(side.Opposite()) : t.OutSide == side.Opposite())) fed = true;
            }
            return (fed ? "Automatic: a conveyor feeds it" : "Manual: drop something in, or click it while carrying something") + $"\nShredded: {Shredded}";
        }
    }

    // ---------- From a conveyor ----------

    public bool CanReceive(ConveyorItem item, Dir fromSide) => queue.Count < capacity;

    public void Receive(ConveyorItem item) => Feed(item.gameObject);

    // ---------- Dropped in ----------

    // Something falls into the trigger on top (not while the player still carries it)
    void OnTriggerEnter(Collider other)
    {
        GameObject thing = null;
        Toy toy = other.GetComponentInParent<Toy>();
        Box box = other.GetComponentInParent<Box>();
        if (toy != null && !toy.Locked) thing = toy.gameObject;
        else if (box != null && !box.Locked) thing = box.gameObject;
        if (thing == null || thing == PlayerHands.HeldObject || queue.Contains(thing)) return;
        Feed(thing);
    }

    // ---------- By hand ----------

    public bool Feed(GameObject obj)
    {
        if (obj == null || queue.Count >= capacity) return false;
        if (obj.TryGetComponent(out SpoutLaunch launch)) launch.CancelAndRestoreScale();

        // Hide it inside the machine
        foreach (Collider c in obj.GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (Rigidbody rb in obj.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
        queue.Enqueue(obj);
        if (!busy) StartCoroutine(ShredRoutine());
        return true;
    }

    private IEnumerator ShredRoutine()
    {
        busy = true;
        while (queue.Count > 0)
        {
            GameObject obj = queue.Dequeue();
            if (obj == null) continue;

            // Sink into the tree and shrink away. (A ragdoll's root isn't where the toy is, so move it by its centre.)
            Vector3 centre = CentreOf(obj);
            Vector3 offset = centre - obj.transform.position;
            Vector3 end = mouth != null ? mouth.position : transform.position + Vector3.up * 1.2f;
            Vector3 startScale = obj.transform.localScale;
            for (float t = 0f; t < ShredTime; t += Time.deltaTime)
            {
                if (obj == null) break;
                float k = t / ShredTime;
                float size = 1f - k;
                obj.transform.localScale = startScale * size;
                obj.transform.position = Vector3.Lerp(centre, end, Mathf.Min(1f, k * 3f)) - offset * size + Random.insideUnitSphere * 0.03f;
                yield return null;
            }

            if (obj != null) Destroy(obj);
            Shredded++;
        }
        busy = false;
    }

    private static Vector3 CentreOf(GameObject obj)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return obj.transform.position;
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b.center;
    }
}
