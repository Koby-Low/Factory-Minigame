using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum BoxStamp { None, Good, Golden, Reduced, Damaged }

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

    public ToyDefinition ContentsToy { get; private set; }
    public ToyQuality ContentsQuality { get; private set; }
    public bool IsFilled => ContentsToy != null;
    public bool IsCatching { get; private set; }
    public BoxStamp Stamp { get; private set; }
    public bool Locked { get; set; }
    public Vector3 ContentsPoint => contentsAnchor != null ? contentsAnchor.position : transform.position + Vector3.up * 0.5f;

    public float BottomOffset { get; private set; }
    public Vector2 HalfExtentsXZ { get; private set; }

    private GameObject spiralMark;
    private Toy catchingToy;

    void Awake()
    {
        FactoryLayers.SetItemLayer(gameObject);
        MeasureSize();
    }


    void OnTriggerStay(Collider other)
    {
        if (IsFilled || IsCatching) return;
        Toy toy = other.GetComponentInParent<Toy>();
        if (toy == null || toy.Locked || toy.gameObject == PlayerHands.HeldObject) return;
        StartCoroutine(CatchToy(toy.gameObject));
    }

    public bool TryPutToyIn(GameObject toy)
    {
        if (IsFilled || IsCatching || toy == null) return false;
        StartCoroutine(CatchToy(toy));
        return true;
    }

    public bool PutInDirectly(GameObject toy)
    {
        if (IsFilled || IsCatching || toy == null) return false;
        TakeContentsFrom(toy);
        return true;
    }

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

    private void TakeContentsFrom(GameObject toy)
    {
        if (toy.TryGetComponent(out SpoutLaunch launch)) launch.CancelAndRestoreScale();
        Toy info = toy.GetComponent<Toy>();
        ContentsToy = info != null ? info.Definition : null;
        ContentsQuality = info != null ? info.Quality : ToyQuality.Normal;
        Vector3 baseScale = info != null ? info.BaseScale : Vector3.one;
        if (contentsAnchor == null) { Destroy(toy); return; }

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


    public void SetStamp(BoxStamp stamp)
    {
        Stamp = stamp;
        RefreshLook();
    }

    private void RefreshLook()
    {
        bool spiralled = Stamp == BoxStamp.Reduced || Stamp == BoxStamp.Damaged;
        if (spiralled && spiralMark == null && spiralMarkMaterial != null) spiralMark = MakeSpiralMark();
        if (spiralMark == null) return;
        spiralMark.SetActive(spiralled);
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", Stamp == BoxStamp.Damaged ? new Color(1f, 0.15f, 0.25f, 0.95f) : new Color(1f, 0.6f, 0.12f, 0.95f));
        spiralMark.GetComponent<Renderer>().SetPropertyBlock(block);
    }

    private GameObject MakeSpiralMark()
    {
        GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
        mark.name = "Spiral Mark";
        Destroy(mark.GetComponent<Collider>());
        mark.AddComponent<Spinner>().degreesPerSecond = 70f;
        mark.transform.SetParent(transform, false);
        mark.transform.localPosition = new Vector3(0f, -BottomOffset + 0.012f, 0f);
        mark.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        mark.transform.localScale = new Vector3(spiralMarkSize, spiralMarkSize, 1f);
        var r = mark.GetComponent<Renderer>();
        r.sharedMaterial = spiralMarkMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return mark;
    }


    private void MeasureSize()
    {
        Physics.SyncTransforms();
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
