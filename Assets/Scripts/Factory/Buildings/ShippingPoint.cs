using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ShippingPoint : GridBuilding, IItemReceiver
{
    [Tooltip("The mirror (turns to face the cups).")]
    [SerializeField] private Transform mirror;
    [SerializeField] private Renderer glass;
    [SerializeField] private float turnSpeed = 240f;
    [Tooltip("How far before the edge of this cell (along the belt) a cup starts gliding into the glass.")]
    [SerializeField] private float glideDistance = 1.5f;

    public override string GroupName => "Shipping points";
    public int BoxesSold { get; private set; }
    public float Earned { get; private set; }

    public override string Status => $"Boxes sold: {BoxesSold}\nEarned here: €{Earned:0.##}";

    private Quaternion targetRotation;
    private bool aimed;
    private float flash;
    private Color glow;
    private MaterialPropertyBlock block;
    private readonly Dictionary<ConveyorItem, Vector3> gliding = new Dictionary<ConveyorItem, Vector3>();
    private readonly List<ConveyorItem> stillGliding = new List<ConveyorItem>();

    void Awake()
    {
        if (glass != null && glass.sharedMaterial != null && glass.sharedMaterial.HasProperty("_EmissionColor"))
            glow = glass.sharedMaterial.GetColor("_EmissionColor");
    }

    public bool CanReceive(ConveyorItem item, Dir fromSide) => true;

    public void Receive(ConveyorItem item)
    {
        Box box = item.Box;
        float money = Economy.Instance != null ? Economy.Instance.Sell(box) : 0f;
        BoxesSold++;
        Earned += money;

        bool empty = box == null || box.ContentsToy == null;
        if (empty) GameUI.Instance.Toast("An empty teacup! The customers are not amused.");

        bool bad = empty || box.ContentsQuality == ToyQuality.Damaged;
        FactoryAudio.Play(bad ? FactoryAudio.Sound.MirrorBad : FactoryAudio.Sound.MirrorGood, glass != null ? glass.bounds.center : transform.position);

        gliding.Remove(item);
        StartCoroutine(Swallow(item.gameObject));
    }

    void Update()
    {
        if (mirror != null && FactoryGrid.Instance != null)
        {
            if (!aimed) { targetRotation = mirror.rotation; aimed = true; }
            float best = -1f;
            foreach (var (_, item, side) in Incoming())
            {
                if (item.Progress <= best) continue;
                best = item.Progress;
                targetRotation = Quaternion.LookRotation(side.ToVector3(), Vector3.up);
            }
            mirror.rotation = Quaternion.RotateTowards(mirror.rotation, targetRotation, turnSpeed * Time.deltaTime);
        }

        if (glass != null)
        {
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 1.5f);
            if (block == null) block = new MaterialPropertyBlock();
            glass.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", glow * (1f + 4f * flash * flash));
            glass.SetPropertyBlock(block);
        }
    }

    void LateUpdate()
    {
        stillGliding.Clear();
        if (FactoryGrid.Instance != null && ConveyorSystem.Instance != null && glass != null)
        {
            Vector3 glassMiddle = glass.bounds.center;
            foreach (var (tile, item, _) in Incoming())
            {
                float left = tile.Length - item.Progress;
                if (left >= glideDistance) continue;
                if (!gliding.ContainsKey(item)) gliding[item] = item.transform.localScale;
                stillGliding.Add(item);

                float t = 1f - left / glideDistance;
                Vector3 onBelt = tile.PathPoint(item, out _) + Vector3.up * (item.Box != null ? item.Box.BottomOffset : 0f);
                Vector3 inGlass = new Vector3(glassMiddle.x, onBelt.y, glassMiddle.z);
                item.transform.position = Vector3.Lerp(onBelt, inGlass, t * t * (3f - 2f * t));
                item.transform.localScale = gliding[item] * Mathf.Lerp(1f, 0.15f, t * t);
            }
        }
        if (gliding.Count == stillGliding.Count) return;
        foreach (ConveyorItem item in new List<ConveyorItem>(gliding.Keys))
        {
            if (stillGliding.Contains(item)) continue;
            if (item != null)
            {
                Vector3 s = gliding[item];
                Transform p = item.transform.parent;
                item.transform.localScale = p != null
                    ? new Vector3(
                        Mathf.Abs(p.lossyScale.x) > 1e-5f ? s.x / p.lossyScale.x : s.x,
                        Mathf.Abs(p.lossyScale.y) > 1e-5f ? s.y / p.lossyScale.y : s.y,
                        Mathf.Abs(p.lossyScale.z) > 1e-5f ? s.z / p.lossyScale.z : s.z)
                    : s;
            }
            gliding.Remove(item);
        }
    }

    private IEnumerable<(ConveyorTile tile, ConveyorItem item, Dir side)> Incoming()
    {
        for (int i = 0; i < 4; i++)
        {
            Dir side = (Dir)i;
            ConveyorTile tile = FactoryGrid.Instance.Get<ConveyorTile>(Cell + side.Offset());
            if (tile == null) continue;
            foreach (ConveyorItem item in tile.Items)
                if (item != null && item.ExitDecided && item.ExitSide == side.Opposite()) yield return (tile, item, side);
        }
    }

    private IEnumerator Swallow(GameObject cup)
    {
        foreach (Collider c in cup.GetComponentsInChildren<Collider>()) c.enabled = false;
        Vector3 start = cup.transform.position;
        Vector3 startScale = cup.transform.localScale;
        Vector3 end = glass != null ? glass.bounds.center : transform.position;
        end.y = start.y;
        float duration = Mathf.Lerp(0.12f, 0.5f, Mathf.Clamp01(Vector3.Distance(start, end) / 1.3f));
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            if (cup == null) yield break;
            float t = time / duration;
            cup.transform.position = Vector3.Lerp(start, end, t * t * (3f - 2f * t));
            cup.transform.localScale = startScale * Mathf.Lerp(1f, 0.05f, t);
            yield return null;
        }
        MagicFx.Burst(end + Vector3.up * 0.5f, 18, 0.5f, 1.2f);
        flash = 1f;
        if (cup != null) Destroy(cup);
    }
}
