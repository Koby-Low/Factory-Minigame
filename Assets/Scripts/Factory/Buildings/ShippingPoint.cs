using System.Collections;
using UnityEngine;

// Boxes delivered here by a conveyor (from any side) are sold.
// It's the looking-glass: it turns to face the next teacup coming in, and the cup glides into the glass and is gone.
public class ShippingPoint : GridBuilding, IItemReceiver
{
    [Tooltip("The mirror (turns to face the cups).")]
    [SerializeField] private Transform mirror;
    [SerializeField] private Renderer glass;
    [SerializeField] private float turnSpeed = 240f;
    [SerializeField] private float swallowTime = 0.5f;

    public override string GroupName => "Shipping points";
    public int BoxesSold { get; private set; }
    public float Earned { get; private set; }

    public override string Status => $"Boxes sold: {BoxesSold}\nEarned here: €{Earned:0.##}";

    private Quaternion targetRotation;
    private bool aimed;
    private float flash;
    private Color glow;
    private MaterialPropertyBlock block;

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
        string text = empty ? "EMPTY BOX! Customers are angry" : (money >= 0f ? $"+€{money:0.##}" : $"-€{-money:0.##}");
        Color colour = empty || money < 0f ? new Color(1f, 0.3f, 0.25f) : money > 0f ? new Color(0.3f, 1f, 0.4f) : Color.white;
        FloatingText.Spawn(text, transform.position + Vector3.up * 3.2f, colour);

        StartCoroutine(Swallow(item.gameObject));
    }

    void Update()
    {
        if (mirror != null && FactoryGrid.Instance != null)
        {
            if (!aimed) { targetRotation = mirror.rotation; aimed = true; }
            // Face the side whose next cup is closest to arriving
            float best = -1f;
            for (int i = 0; i < 4; i++)
            {
                Dir side = (Dir)i;
                ConveyorTile tile = FactoryGrid.Instance.Get<ConveyorTile>(Cell + side.Offset());
                if (tile == null) continue;
                foreach (ConveyorItem item in tile.Items)
                {
                    if (item == null || !item.ExitDecided || item.ExitSide != side.Opposite() || item.Progress <= best) continue;
                    best = item.Progress;
                    targetRotation = Quaternion.LookRotation(side.ToVector3(), Vector3.up);
                }
            }
            mirror.rotation = Quaternion.RotateTowards(mirror.rotation, targetRotation, turnSpeed * Time.deltaTime);
        }

        // The glass lights up for a moment when a cup goes through
        if (glass != null)
        {
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 1.5f);
            if (block == null) block = new MaterialPropertyBlock();
            glass.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", glow * (1f + 4f * flash * flash));
            glass.SetPropertyBlock(block);
        }
    }

    // Through the looking-glass: the cup glides into the glass, getting smaller, and is gone
    private IEnumerator Swallow(GameObject cup)
    {
        foreach (Collider c in cup.GetComponentsInChildren<Collider>()) c.enabled = false;
        Vector3 start = cup.transform.position;
        Vector3 startScale = cup.transform.localScale;
        Vector3 end = glass != null ? glass.bounds.center : transform.position;
        end.y = start.y;
        for (float time = 0f; time < swallowTime; time += Time.deltaTime)
        {
            if (cup == null) yield break;
            float t = time / swallowTime;
            cup.transform.position = Vector3.Lerp(start, end, t * t * (3f - 2f * t));
            cup.transform.localScale = startScale * Mathf.Lerp(1f, 0.1f, t * t);
            yield return null;
        }
        MagicFx.Burst(end + Vector3.up * 0.5f, 18, 0.5f, 1.2f);
        flash = 1f;
        if (cup != null) Destroy(cup);
    }
}
