using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// What a scanner stamped on a teacup
public enum BoxStamp { None, Good, Golden, Reduced, Damaged }

// A teacup: what the factory packs a toy (a top hat) in, and what the belts carry and the mirror sells.
//  - A toy dropped into the trigger above the cup falls in and stays visible inside (OnTriggerStay).
//  - The automatic boxer puts a hat straight in (PutInDirectly).
//  - On the belts a cup can get damaged by bumping into others, and a scanner stamps it. Discounted or damaged
//    stamps show a turning spiral under the cup.
public class Box : MonoBehaviour
{
    [Header("Catching a toy")]
    [Tooltip("Where a caught toy is shown inside the cup.")]
    [SerializeField] private Transform contentsAnchor;
    [Tooltip("Above the cup: a caught toy is moved here and falls in.")]
    [SerializeField] private Transform dropPoint;
    [Tooltip("How long a caught toy falls before it counts as in the cup.")]
    [SerializeField] private float timeBeforeDisappear = 0.5f;
    [Tooltip("The cup's walls: a caught toy falls through them, so it drops inside instead of landing on the rim.")]
    [SerializeField] private List<Collider> wallColliders = new List<Collider>();

    [Header("Spiral under a discounted or damaged cup")]
    [SerializeField] private Material spiralMarkMaterial;
    [SerializeField] private float spiralMarkSize = 1.7f;

    // The toy inside (null = empty)
    public ToyDefinition ContentsToy { get; private set; }
    public ToyQuality ContentsQuality { get; private set; }
    public bool IsFilled => ContentsToy != null;
    public bool IsCatching { get; private set; }
    // Bumped on a belt. The toy inside stays as it is.
    public bool IsDamaged { get; private set; }
    public BoxStamp Stamp { get; private set; }
    // Cup quality (from the Box quality upgrade): better cups get damaged less
    public int Tier { get; private set; }
    public float DamageResistance { get; private set; } = 1f;
    // Held by a machine (the automatic boxer's waiting cup): the player can't pick it up
    public bool Locked { get; set; }
    public Vector3 ContentsPoint => contentsAnchor != null ? contentsAnchor.position : transform.position + Vector3.up * 0.5f;

    // Size, measured from the colliders once: the belts use it to place and space the cups
    public float BottomOffset { get; private set; }     // from the pivot down to the bottom
    public Vector2 HalfExtentsXZ { get; private set; }  // half width and half depth

    private Color tierColour = Color.white;
    private GameObject spiralMark;
    private Toy catchingToy;

    void Awake()
    {
        FactoryLayers.SetItemLayer(gameObject);   // the player walks through cups
        MeasureSize();
    }

    // ---------- Toys going in ----------

    // A toy dropped (or put) into the trigger above the cup. Stay, not Enter, also catches a toy let go inside it.
    void OnTriggerStay(Collider other)
    {
        if (IsFilled || IsCatching) return;
        Toy toy = other.GetComponentInParent<Toy>();
        if (toy == null || toy.Locked || toy.gameObject == PlayerHands.HeldObject) return;   // not out of the player's hands
        StartCoroutine(CatchToy(toy.gameObject));
    }

    // The player puts the toy they carry into this cup
    public bool TryPutToyIn(GameObject toy)
    {
        if (IsFilled || IsCatching || toy == null) return false;
        StartCoroutine(CatchToy(toy));
        return true;
    }

    // A machine puts a toy straight in: it's in at once
    public bool PutInDirectly(GameObject toy)
    {
        if (IsFilled || IsCatching || toy == null) return false;
        TakeContentsFrom(toy);
        return true;
    }

    // The toy drops in from above, through the walls, then becomes part of the cup
    private IEnumerator CatchToy(GameObject toy)
    {
        if (toy == null) yield break;
        IsCatching = true;
        if (toy.TryGetComponent(out SpoutLaunch launch)) launch.CancelAndRestoreScale();
        catchingToy = toy.GetComponent<Toy>();
        if (catchingToy != null) catchingToy.Locked = true;

        SetPassesThroughWalls(toy, true);
        Rigidbody body = toy.GetComponent<Rigidbody>();
        if (body != null && !body.isKinematic) body.linearVelocity = Vector3.zero;
        if (dropPoint != null) toy.transform.position = dropPoint.position;

        yield return new WaitForSeconds(timeBeforeDisappear);

        if (toy != null)
        {
            SetPassesThroughWalls(toy, false);
            if (toy == PlayerHands.HeldObject)
            {
                if (catchingToy != null) catchingToy.Locked = false;
            }
            else
            {
                TakeContentsFrom(toy);
            }
        }
        catchingToy = null;
        IsCatching = false;
    }

    void OnDestroy()
    {
        if (catchingToy != null) catchingToy.Locked = false;
    }

    // Remembers what the toy is, and shows it standing still inside the cup
    private void TakeContentsFrom(GameObject toy)
    {
        if (toy.TryGetComponent(out SpoutLaunch launch)) launch.CancelAndRestoreScale();
        Toy info = toy.GetComponent<Toy>();
        ContentsToy = info != null ? info.Definition : null;
        ContentsQuality = info != null ? info.Quality : ToyQuality.Normal;
        Vector3 baseScale = info != null ? info.BaseScale : Vector3.one;
        if (contentsAnchor == null) { Destroy(toy); return; }

        // No more physics or scripts on it: it's just a picture of the toy now
        foreach (Rigidbody rb in toy.GetComponentsInChildren<Rigidbody>()) Destroy(rb);
        foreach (Collider c in toy.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (MonoBehaviour m in toy.GetComponentsInChildren<MonoBehaviour>()) Destroy(m);
        toy.transform.SetParent(contentsAnchor, false);
        toy.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        toy.transform.localScale = baseScale;
    }

    private void SetPassesThroughWalls(GameObject toy, bool passThrough)
    {
        foreach (Collider toyCollider in toy.GetComponentsInChildren<Collider>())
            foreach (Collider wall in wallColliders)
                if (wall != null) Physics.IgnoreCollision(toyCollider, wall, passThrough);
    }

    // ---------- Damage, stamp and quality ----------

    public void MarkDamaged()
    {
        if (IsDamaged) return;
        IsDamaged = true;
        FactoryAudio.Play(FactoryAudio.Sound.CupBreak, transform.position);
        RefreshLook();
    }

    public void SetStamp(BoxStamp stamp)
    {
        Stamp = stamp;
        RefreshLook();
    }

    public void SetTier(int tier, Color colour, float damageResistance)
    {
        Tier = tier;
        tierColour = colour;
        DamageResistance = damageResistance;
        RefreshLook();
    }

    // The cup's colour shows its tier (darker when damaged); a discounted or damaged stamp adds the spiral
    private void RefreshLook()
    {
        Color colour = IsDamaged ? tierColour * new Color(0.55f, 0.42f, 0.38f, 1f) : tierColour;
        var block = new MaterialPropertyBlock();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (spiralMark != null && r.gameObject == spiralMark) continue;
            if (contentsAnchor != null && r.transform.IsChildOf(contentsAnchor)) continue;   // not the toy inside
            Color own = r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : Color.white;
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", own * colour);
            r.SetPropertyBlock(block);
        }

        bool spiralled = Stamp == BoxStamp.Reduced || Stamp == BoxStamp.Damaged;
        if (spiralled && spiralMark == null && spiralMarkMaterial != null) spiralMark = MakeSpiralMark();
        if (spiralMark != null)
        {
            spiralMark.SetActive(spiralled);
            block.Clear();
            block.SetColor("_BaseColor", Stamp == BoxStamp.Damaged ? new Color(1f, 0.15f, 0.25f, 0.95f) : new Color(1f, 0.6f, 0.12f, 0.95f));
            spiralMark.GetComponent<Renderer>().SetPropertyBlock(block);
        }
    }

    // A flat, turning spiral lying just above whatever the cup stands on
    private GameObject MakeSpiralMark()
    {
        GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
        mark.name = "Spiral Mark";
        Destroy(mark.GetComponent<Collider>());
        mark.AddComponent<NoHighlight>();
        mark.AddComponent<Spinner>().degreesPerSecond = 70f;
        mark.transform.SetParent(transform, false);
        mark.transform.localPosition = new Vector3(0f, -BottomOffset + 0.012f, 0f);
        mark.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // lying flat, facing up
        mark.transform.localScale = new Vector3(spiralMarkSize, spiralMarkSize, 1f);
        var r = mark.GetComponent<Renderer>();
        r.sharedMaterial = spiralMarkMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return mark;
    }

    // ---------- Size ----------

    private void MeasureSize()
    {
        Physics.SyncTransforms();   // collider bounds lag behind a cup that was just moved after spawning
        bool found = false;
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger) continue;
            if (!found) { bounds = c.bounds; found = true; }
            else bounds.Encapsulate(c.bounds);
        }
        BottomOffset = found ? transform.position.y - bounds.min.y : 0f;
        HalfExtentsXZ = found ? new Vector2(bounds.extents.x, bounds.extents.z) : new Vector2(0.5f, 0.5f);
    }
}
