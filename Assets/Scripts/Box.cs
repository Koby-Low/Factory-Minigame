using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// What a scanner stamped on a box
public enum BoxStamp { None, Good, Golden, Reduced, Damaged }

// Put this on the box's root object (tagged "Box"), together with:
// - a Rigidbody
// - the solid Box Colliders for the bottom and walls
// - a larger trigger Box Collider (the "catch zone")
// When a toy is thrown or dropped into the catch zone, it is placed above the box,
// falls in and disappears. Then the flaps fold shut and become part of the box.
[RequireComponent(typeof(Rigidbody))]
public class Box : MonoBehaviour
{
    [System.Serializable]
    public class Flap
    {
        public HingeJoint hinge;

        [Tooltip("Set by the 'Record Closed Poses' menu. When on, the recorded pose is used and the settings below are ignored.")]
        public bool hasRecordedPose;
        [HideInInspector] public Quaternion closedLocalRotation = Quaternion.identity;
        [HideInInspector] public Quaternion openLocalRotation = Quaternion.identity;

        [Tooltip("On: closed rotation = the flap's Inspector rotation at the start + Closed Rotation Offset (simplest).\nOff: rotate Closed Angle degrees around the hinge axis.")]
        public bool useInspectorRotation = true;

        [Tooltip("Added to the flap's Inspector rotation (X, Y, Z) at the start of the game. E.g. (180, 0, 0) or (-180, 0, 0).")]
        public Vector3 closedRotationOffset = new Vector3(180f, 0f, 0f);

        [Tooltip("Only used when 'Use Inspector Rotation' is off: degrees around the hinge axis, relative to the starting pose.")]
        public float closedAngle = -180f;
    }

    [SerializeField] private string toyTag = "Toy";

    [Header("Catching")]
    [Tooltip("Optional: an empty child above the box opening. Leave empty to use Drop Height.")]
    [SerializeField] private Transform dropPoint;
    [SerializeField] private float dropHeight = 0.6f;
    [Tooltip("How long the toy is visible falling in before it disappears.")]
    [SerializeField] private float timeBeforeDisappear = 0.8f;

    [Header("Walls")]
    [Tooltip("The wall colliders. They stop the box sinking into the floor when it lies on its side or upside down, but a toy being caught falls through them, so it still drops visibly into the box.")]
    [SerializeField] private List<Collider> wallColliders = new List<Collider>();

    [Header("Flaps")]
    [SerializeField] private List<Flap> flaps = new List<Flap>();
    [SerializeField] private float flapCloseTime = 0.35f;
    [Tooltip("Delay between each flap, so they fold one after another.")]
    [SerializeField] private float flapStagger = 0.08f;

    [Header("Self-righting on the desk")]
    [Tooltip("When the box ends up tilted or on its side on the desk, it turns itself upright.")]
    [SerializeField] private bool uprightOnDesk = true;
    [Tooltip("Only right itself once the box has (almost) stopped moving.")]
    [SerializeField] private float uprightSpeedThreshold = 0.4f;
    [Tooltip("Tilts smaller than this (degrees) are left alone.")]
    [SerializeField] private float tiltThreshold = 5f;
    [SerializeField] private float uprightDuration = 0.3f;

    [Header("Contents on show (optional)")]
    [Tooltip("When set, a toy put in stays visible here (e.g. a hat in a teacup) instead of disappearing.")]
    [SerializeField] private Transform contentsAnchor;
    [Tooltip("Moves the stamp and damage markers (e.g. to the rim of a cup, so they don't cover what's inside).")]
    [SerializeField] private Vector3 markerOffset;
    [Tooltip("Show the coloured stamp tag and the red damage tag on top (off for the teacups: they only get the spiral).")]
    [SerializeField] private bool showTags = true;
    [Tooltip("A flat spiral that turns under the box once a scanner finds its toy reduced or damaged (tinted per stamp).")]
    [SerializeField] private Material spiralMarkMaterial;
    [SerializeField] private float spiralMarkSize = 1.3f;

    [Header("UI (optional)")]
    [SerializeField] private GameUI gameUI;

    // Shared by all boxes: how many toys have been boxed this shift
    private static int toysBoxed = 0;

    public bool IsFilled { get; private set; }
    public bool FlapsClosed { get; private set; }
    public string ContentsName { get; private set; }

    // The general colour of each toy put in this box (used by the Incinerator for mixed particles)
    public IReadOnlyList<Color> ContentsColours => contentsColours;
    private readonly List<Color> contentsColours = new List<Color>();

    // ---------- Factory ----------

    // The toy inside (null = empty)
    public ToyDefinition ContentsToy { get; private set; }
    public ToyQuality ContentsQuality { get; private set; }
    // Damaged on the conveyor by bumping into other boxes. The toy inside stays as it is.
    public bool IsDamaged { get; private set; }
    // Put on by a scanner: what quality the toy inside is
    public BoxStamp Stamp { get; private set; }
    // Box quality (0 = basic). Better boxes get damaged less on the conveyor.
    public int Tier { get; private set; }
    public float DamageResistance { get; private set; } = 1f;   // multiplies the damage chance
    public bool IsCatching => isCatching;
    // Held by a machine (the automatic boxer's waiting teacup): the player can't pick it up
    public bool Locked { get; set; }
    // Where a toy goes in (just above the inside)
    public Vector3 ContentsPoint => contentsAnchor != null ? contentsAnchor.position : transform.position + Vector3.up * dropHeight;
    // Distance from the pivot to the top of the walls
    public float TopOffset { get; private set; }

    private Color tierColour = Color.white;
    private GameObject stampMarker;
    private GameObject damageMarker;
    private GameObject spiralMark;

    // Used by the desk placement (measured once, with the box standing upright)
    public float BottomOffset { get; private set; }     // distance from the pivot to the bottom of the box
    public Vector2 HalfExtentsXZ { get; private set; }  // half width (x) and half depth (z) of the box

    private Rigidbody rb;
    private bool isCatching;
    private bool isUprighting;
    private readonly List<Quaternion> flapStartRotations = new List<Quaternion>();
    private readonly List<Vector3> flapAxes = new List<Vector3>();
    private readonly List<Vector3> flapStartEulers = new List<Vector3>();

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        FactoryLayers.SetItemLayer(gameObject);   // the player walks through boxes

        if (gameUI == null)
        {
            gameUI = FindAnyObjectByType<GameUI>();
        }

        // The hinge angle 0 is the flap's pose when the game starts
        foreach (Flap flap in flaps)
        {
            flapStartRotations.Add(flap.hinge != null ? flap.hinge.transform.localRotation : Quaternion.identity);
            flapStartEulers.Add(flap.hinge != null ? GetInspectorEuler(flap.hinge.transform) : Vector3.zero);
            flapAxes.Add(flap.hinge != null ? flap.hinge.axis : Vector3.right);   // remembered, since the hinge gets removed on closing
        }
    }

    void Start()
    {
        MeasureSize();
    }

    // Call this when a new shift starts (e.g. from a GameManager)
    public static void ResetCount()
    {
        toysBoxed = 0;
    }

    // The colliders that make up the box body (bottom, walls, and closed flaps), excluding the catch trigger
    public List<Collider> GetSolidColliders()
    {
        List<Collider> result = new List<Collider>();

        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            if (!col.isTrigger && col.attachedRigidbody == rb)
                result.Add(col);
        }

        return result;
    }

    // ---------- catching toys ----------

    // Stay (instead of Enter) also catches a toy that was released while already inside the zone
    void OnTriggerStay(Collider other)
    {
        if (IsFilled || isCatching || FlapsClosed)
            return;

        GameObject toy = FindToyRoot(other.transform);

        if (toy == null)
            return;

        // Don't grab a toy out of the player's hands
        if (toy == GrabAndThrow.HeldObject || toy == PlayerHands.HeldObject)
            return;

        StartCoroutine(CatchToy(toy));
    }

    // The player puts a toy in this box (it's dropped in and the flaps close)
    public bool TryPutToyIn(GameObject toy)
    {
        if (IsFilled || isCatching || FlapsClosed || toy == null)
            return false;

        StartCoroutine(CatchToy(toy));
        return true;
    }

    // The automatic boxer: the toy goes straight in, no physical toy needed
    public void FillInstantly(ToyDefinition toy, ToyQuality quality)
    {
        if (IsFilled) return;
        ContentsToy = toy;
        ContentsQuality = quality;
        ContentsName = toy != null ? toy.toyName : "";
        if (toy != null && toy.prefab != null) contentsColours.Add(ObjectColour.Of(toy.prefab));
        IsFilled = true;
        toysBoxed++;
        if (contentsAnchor != null && toy != null && toy.prefab != null)
        {
            GameObject shown = Instantiate(toy.prefab);
            Toy info = shown.GetComponent<Toy>();
            if (info != null) { if (info.Definition == null) info.Definition = toy; info.SetQuality(quality); }
            ShowAsContents(shown);
        }
        StartCoroutine(CloseFlaps());
    }

    // A machine drops a real toy straight in (no falling): it's in at once
    public bool PutInDirectly(GameObject toy)
    {
        if (IsFilled || isCatching || toy == null) return false;
        TakeContentsFrom(toy);
        StartCoroutine(CloseFlaps());
        return true;
    }

    // Remembers what the toy is, then shows it inside (or removes it if this box doesn't show its contents)
    private void TakeContentsFrom(GameObject toy)
    {
        ContentsName = toy.name.Replace("(Clone)", "").Trim();
        contentsColours.Add(ObjectColour.Of(toy));
        Toy toyInfo = toy.GetComponent<Toy>();
        ContentsToy = toyInfo != null ? toyInfo.Definition : null;
        ContentsQuality = toyInfo != null ? toyInfo.Quality : ToyQuality.Normal;
        if (ContentsToy != null) ContentsName = ContentsToy.toyName;
        IsFilled = true;
        toysBoxed++;
        if (contentsAnchor != null) ShowAsContents(toy);
        else Destroy(toy);
    }

    // Turns a toy into a still part of this box, standing upright inside it
    private void ShowAsContents(GameObject toy)
    {
        foreach (Joint j in toy.GetComponentsInChildren<Joint>()) DestroyImmediate(j);
        foreach (Rigidbody body in toy.GetComponentsInChildren<Rigidbody>()) DestroyImmediate(body);
        foreach (Collider c in toy.GetComponentsInChildren<Collider>()) DestroyImmediate(c);
        foreach (MonoBehaviour m in toy.GetComponentsInChildren<MonoBehaviour>()) Destroy(m);
        foreach (Transform t in toy.GetComponentsInChildren<Transform>(true)) t.tag = "Untagged";
        toy.transform.SetParent(contentsAnchor, true);
        StartCoroutine(SettleContents(toy.transform));
    }

    // Slides the toy into its place inside
    private IEnumerator SettleContents(Transform toy)
    {
        Vector3 from = toy.localPosition;
        Quaternion fromRotation = toy.localRotation;
        for (float time = 0f; time < 0.2f && toy != null; time += Time.deltaTime)
        {
            float t = time / 0.2f;
            toy.localPosition = Vector3.Lerp(from, Vector3.zero, t);
            toy.localRotation = Quaternion.Slerp(fromRotation, Quaternion.identity, t);
            yield return null;
        }
        if (toy != null) toy.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    // An empty box going onto a belt is closed, so its loose flaps don't get in the way
    public void CloseEmpty()
    {
        if (IsFilled || isCatching || FlapsClosed) return;
        StartCoroutine(CloseFlaps());
    }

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

    // Blockout looks: tier = box colour, damaged = darker + red marker, stamp = coloured tag on top
    private void RefreshLook()
    {
        Color colour = IsDamaged ? tierColour * new Color(0.55f, 0.42f, 0.38f, 1f) : tierColour;
        var block = new MaterialPropertyBlock();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r.transform.IsChildOf(transform) && (stampMarker == null || !r.transform.IsChildOf(stampMarker.transform))
                && (damageMarker == null || !r.transform.IsChildOf(damageMarker.transform))
                && (spiralMark == null || !r.transform.IsChildOf(spiralMark.transform))
                && (contentsAnchor == null || !r.transform.IsChildOf(contentsAnchor)))
            {
                // Tint on top of the material's own colour (so a basic box stays cardboard-coloured)
                Color own = r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : Color.white;
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", own * colour);
                r.SetPropertyBlock(block);
            }
        }

        if (Stamp != BoxStamp.None && showTags)
        {
            if (stampMarker == null) stampMarker = MakeMarker("Stamp", new Vector3(0.45f, 0.04f, 0.45f), new Vector3(0f, 0f, 0f));
            Color stampColour = Stamp == BoxStamp.Good ? new Color(0.2f, 0.85f, 0.3f)
                              : Stamp == BoxStamp.Golden ? new Color(1f, 0.8f, 0.1f)
                              : Stamp == BoxStamp.Reduced ? new Color(1f, 0.65f, 0.1f)
                              : new Color(0.9f, 0.1f, 0.1f);
            SetMarkerColour(stampMarker, stampColour);
        }

        // Discounted or damaged toy: a turning spiral under the box
        bool spiralled = Stamp == BoxStamp.Reduced || Stamp == BoxStamp.Damaged;
        if (spiralled && spiralMark == null && spiralMarkMaterial != null) spiralMark = MakeSpiralMark();
        if (spiralMark != null)
        {
            spiralMark.SetActive(spiralled);
            SetMarkerColour(spiralMark, Stamp == BoxStamp.Damaged ? new Color(1f, 0.15f, 0.25f, 0.95f) : new Color(1f, 0.6f, 0.12f, 0.95f));
        }

        if (IsDamaged && damageMarker == null && showTags)
        {
            damageMarker = MakeMarker("Damage", new Vector3(0.2f, 0.12f, 0.6f), new Vector3(0.4f, 0f, 0f));
            damageMarker.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            SetMarkerColour(damageMarker, new Color(0.8f, 0f, 0f));
        }
    }

    private GameObject MakeMarker(string name, Vector3 size, Vector3 offset)
    {
        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        marker.name = name;
        Destroy(marker.GetComponent<Collider>());
        // Child of the (scaled) box root, so its size is divided by the box's scale
        marker.transform.SetParent(transform, false);
        Vector3 s = transform.lossyScale;
        marker.transform.localScale = new Vector3(size.x / s.x, size.y / s.y, size.z / s.z);
        offset += markerOffset;
        marker.transform.localPosition = new Vector3(offset.x / s.x, (TopOffset + 0.05f + markerOffset.y) / s.y, offset.z / s.z);
        return marker;
    }

    // Lying flat just above whatever the box stands on, a little wider than its foot
    private GameObject MakeSpiralMark()
    {
        GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
        mark.name = "Spiral Mark";
        Destroy(mark.GetComponent<Collider>());
        mark.AddComponent<NoHighlight>();
        mark.AddComponent<Spinner>().degreesPerSecond = 70f;
        mark.transform.SetParent(transform, false);
        Vector3 s = transform.lossyScale;
        mark.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        mark.transform.localScale = new Vector3(spiralMarkSize / s.x, spiralMarkSize / s.z, 1f / s.y);
        mark.transform.localPosition = new Vector3(0f, (-BottomOffset + 0.012f) / s.y, 0f);
        var r = mark.GetComponent<Renderer>();
        r.sharedMaterial = spiralMarkMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return mark;
    }

    private static void SetMarkerColour(GameObject marker, Color colour)
    {
        var r = marker.GetComponent<Renderer>();
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", colour);
        r.SetPropertyBlock(block);
    }

    private IEnumerator CatchToy(GameObject toy)
    {
        isCatching = true;

        Rigidbody[] parts = toy.GetComponentsInChildren<Rigidbody>();

        foreach (Rigidbody part in parts)
        {
            part.linearVelocity = Vector3.zero;     // use .velocity in Unity 2022 or older
            part.angularVelocity = Vector3.zero;
        }

        // Let the toy fall through the walls and flaps, so it drops into the box instead of
        // getting stuck on the rim. It still lands on the bottom.
        SetToyPassesThroughWalls(toy, true);

        // Shift the whole toy so its main body part sits above the box
        Vector3 target = dropPoint != null ? dropPoint.position : transform.position + Vector3.up * dropHeight;
        Vector3 mainPartPosition = parts.Length > 0 ? parts[0].position : toy.transform.position;
        toy.transform.position += target - mainPartPosition;
        Physics.SyncTransforms();

        yield return new WaitForSeconds(timeBeforeDisappear);

        if (toy != null)
        {
            SetToyPassesThroughWalls(toy, false);
            TakeContentsFrom(toy);

            if (gameUI != null)
            {
                gameUI.UpdateCropsPlaced(toysBoxed);   // rename to UpdateToysBoxed in GameUI later
            }

            yield return StartCoroutine(CloseFlaps());
        }

        isCatching = false;
    }

    // ---------- self-righting on the desk ----------

    void OnCollisionStay(Collision collision)
    {
        if (!uprightOnDesk || isUprighting)
            return;

        // Not while the player is carrying it
        if (GrabAndThrow.HeldObject == gameObject || rb.isKinematic)
            return;

        DeskSurface desk = collision.collider.GetComponentInParent<DeskSurface>();
        if (desk == null)
            return;

        // Let a thrown box bounce and settle first
        if (rb.linearVelocity.magnitude > uprightSpeedThreshold)   // use .velocity in Unity 2022 or older
            return;

        // Already standing (close enough to) straight
        if (Vector3.Angle(transform.up, Vector3.up) < tiltThreshold)
            return;

        StartCoroutine(UprightOnDesk(desk));
    }

    private IEnumerator UprightOnDesk(DeskSurface desk)
    {
        isUprighting = true;
        rb.isKinematic = true;

        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;

        // Keep the direction the box is facing, just stand it up straight
        Vector3 facing = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (facing.sqrMagnitude < 0.01f)
            facing = Vector3.ProjectOnPlane(transform.up, Vector3.up); // box lying on its front or back
        if (facing.sqrMagnitude < 0.01f)
            facing = Vector3.forward;

        Quaternion targetRotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
        Vector3 targetPosition = desk.GetPlacementPosition(transform.position, HalfExtentsXZ, BottomOffset);

        float elapsed = 0f;
        while (elapsed < uprightDuration)
        {
            // Stop if the player grabs it halfway
            if (GrabAndThrow.HeldObject == gameObject)
            {
                isUprighting = false;
                yield break;
            }

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / uprightDuration);
            t = t * t * (3f - 2f * t); // ease in-out

            // Lift slightly in the middle so it doesn't scrape through the desk while turning
            Vector3 lift = Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.1f;
            transform.SetPositionAndRotation(Vector3.Lerp(startPosition, targetPosition, t) + lift,
                                             Quaternion.Slerp(startRotation, targetRotation, t));
            yield return null;
        }

        transform.SetPositionAndRotation(targetPosition, targetRotation);
        Physics.SyncTransforms();

        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        isUprighting = false;
    }

    // ---------- flaps ----------

    private IEnumerator CloseFlaps()
    {
        if (FlapsClosed)
            yield break;

        FlapsClosed = true;

        // 1. Take the flaps out of the physics simulation.
        //    The joint goes first, otherwise it would yank the box while the flap rotates.
        List<Rigidbody> flapBodies = new List<Rigidbody>();

        foreach (Flap flap in flaps)
        {
            if (flap.hinge == null) continue;

            Rigidbody flapRb = flap.hinge.GetComponent<Rigidbody>();

            // Free the flap from its limits first, then remove the joint right away
            flap.hinge.useLimits = false;
            flap.hinge.useSpring = false;
            flap.hinge.useMotor = false;
            DestroyImmediate(flap.hinge);

            if (flapRb != null)
            {
                flapRb.isKinematic = true;
                flapRb.detectCollisions = false;   // walls or toys can't block the flap while it folds
                flapBodies.Add(flapRb);
            }
        }

        // Also remove any extra joints left on the flaps (e.g. a duplicate hinge)
        foreach (Rigidbody flapRb in flapBodies)
        {
            foreach (Joint extra in flapRb.GetComponents<Joint>())
                DestroyImmediate(extra);
        }

        yield return null;

        // 2. Fold every flap to its closed angle, one after another
        float totalTime = flapCloseTime + flapStagger * Mathf.Max(0, flaps.Count - 1);
        float elapsed = 0f;

        List<Transform> flapTransforms = new List<Transform>();
        List<Quaternion> fromRotations = new List<Quaternion>();
        List<Quaternion> toRotations = new List<Quaternion>();
        List<Vector3> fromEulers = new List<Vector3>();
        List<Vector3> toEulers = new List<Vector3>();

        for (int i = 0; i < flaps.Count; i++)
        {
            Rigidbody flapRb = i < flapBodies.Count ? flapBodies[i] : null;
            Transform t = flapRb != null ? flapRb.transform : null;
            flapTransforms.Add(t);
            fromRotations.Add(t != null ? t.localRotation : Quaternion.identity);
            toRotations.Add(GetClosedRotation(i));

            // For Inspector-rotation flaps: animate the X/Y/Z numbers directly,
            // so a 180° fold always turns the way the offset's sign says
            Vector3 start = flapStartEulers[i];
            Vector3 current = t != null ? GetInspectorEuler(t) : start;
            fromEulers.Add(new Vector3(
                start.x + Mathf.DeltaAngle(start.x, current.x),
                start.y + Mathf.DeltaAngle(start.y, current.y),
                start.z + Mathf.DeltaAngle(start.z, current.z)));
            toEulers.Add(start + flaps[i].closedRotationOffset);
        }

        while (elapsed < totalTime)
        {
            elapsed += Time.deltaTime;

            for (int i = 0; i < flapTransforms.Count; i++)
            {
                if (flapTransforms[i] == null) continue;

                float start = i * flapStagger;
                float t = Mathf.Clamp01((elapsed - start) / flapCloseTime);
                t = t * t * (3f - 2f * t); // ease in-out
                if (flaps[i].useInspectorRotation && !flaps[i].hasRecordedPose)
                    flapTransforms[i].localRotation = Quaternion.Euler(Vector3.Lerp(fromEulers[i], toEulers[i], t));
                else
                    flapTransforms[i].localRotation = Quaternion.Slerp(fromRotations[i], toRotations[i], t);
            }

            yield return null;
        }

        // 3. Remove the flaps' Rigidbodies: their colliders now belong to the box itself,
        //    so the closed box moves and collides as one solid object.
        foreach (Rigidbody flapRb in flapBodies)
        {
            if (flapRb == null) continue;
            flapRb.detectCollisions = true;
            Destroy(flapRb);
        }

    }

    private Quaternion GetClosedRotation(int index)
    {
        Flap flap = flaps[index];

        if (flap.hasRecordedPose)
        {
            return flap.closedLocalRotation;
        }

        if (flap.useInspectorRotation)
        {
            // Exactly what you see in the Inspector: start rotation + offset
            return Quaternion.Euler(flapStartEulers[index] + flap.closedRotationOffset);
        }

        return flapStartRotations[index] * Quaternion.AngleAxis(flap.closedAngle, flapAxes[index]);
    }

    // Right-click the Box component header in Play mode to test the closing angles
    [ContextMenu("Test: Close Flaps")]
    private void TestCloseFlaps()
    {
        if (Application.isPlaying)
            StartCoroutine(CloseFlaps());
        else
            Debug.Log("Enter Play mode to test closing the flaps.");
    }

    // ---------- recording poses in the editor ----------
    // Workflow (outside Play mode):
    // 1. Right-click the Box component header > "1. Record Open Poses"
    // 2. Rotate each flap bone until it lies closed over the box
    // 3. Right-click > "2. Record Closed Poses (and reopen)"

    [ContextMenu("1. Record Open Poses")]
    private void RecordOpenPoses()
    {
        RecordUndo("Record open flap poses");

        foreach (Flap flap in flaps)
        {
            if (flap.hinge != null)
                flap.openLocalRotation = flap.hinge.transform.localRotation;
        }

        Debug.Log("Open poses recorded. Now rotate each flap closed, then use '2. Record Closed Poses (and reopen)'.");
        MarkDirty();
    }

    [ContextMenu("2. Record Closed Poses (and reopen)")]
    private void RecordClosedPoses()
    {
        RecordUndo("Record closed flap poses");

        foreach (Flap flap in flaps)
        {
            if (flap.hinge == null) continue;

            Transform t = flap.hinge.transform;
            flap.closedLocalRotation = t.localRotation;
            flap.hasRecordedPose = true;

            // Put the flap back open
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(t, "Reopen flap");
#endif
            t.localRotation = flap.openLocalRotation;

            float angle = Quaternion.Angle(flap.openLocalRotation, flap.closedLocalRotation);
            if (angle > 170f)
                Debug.LogWarning($"{t.name}: open and closed are {angle:0}° apart. Close to 180° the fold direction is ambiguous; open the flap slightly less in its starting pose.", t);
        }

        Debug.Log("Closed poses recorded and flaps reopened.");
        MarkDirty();
    }

    [ContextMenu("Clear Recorded Poses")]
    private void ClearRecordedPoses()
    {
        RecordUndo("Clear flap poses");
        foreach (Flap flap in flaps) flap.hasRecordedPose = false;
        MarkDirty();
    }

    private void RecordUndo(string label)
    {
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, label);
#endif
    }

    private void MarkDirty()
    {
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
        foreach (Flap flap in flaps)
            if (flap.hinge != null) UnityEditor.EditorUtility.SetDirty(flap.hinge.transform);
#endif
    }

    // ---------- helpers ----------

    // localEulerAngles gives 0..360; convert to the -180..180 values the Inspector shows
    private static Vector3 GetInspectorEuler(Transform t)
    {
        Vector3 e = t.localEulerAngles;
        return new Vector3(WrapAngle(e.x), WrapAngle(e.y), WrapAngle(e.z));
    }

    private static float WrapAngle(float angle)
    {
        angle %= 360f;
        if (angle > 180f) angle -= 360f;
        return angle;
    }

    private void MeasureSize()
    {
        Physics.SyncTransforms();   // collider bounds lag behind a box that was just moved after spawning
        List<Collider> solids = GetSolidColliders();

        if (solids.Count == 0)
        {
            BottomOffset = 0f;
            HalfExtentsXZ = new Vector2(0.25f, 0.25f);
            return;
        }

        Bounds bounds = solids[0].bounds;
        for (int i = 1; i < solids.Count; i++)
            bounds.Encapsulate(solids[i].bounds);

        BottomOffset = transform.position.y - bounds.min.y;
        TopOffset = bounds.max.y - transform.position.y;
        HalfExtentsXZ = new Vector2(bounds.extents.x, bounds.extents.z);
    }

    private void SetToyPassesThroughWalls(GameObject toy, bool passThrough)
    {
        List<Collider> boxColliders = new List<Collider>(wallColliders);
        foreach (Flap flap in flaps)
        {
            if (flap.hinge != null)
                boxColliders.AddRange(flap.hinge.GetComponents<Collider>());
        }

        foreach (Collider toyCol in toy.GetComponentsInChildren<Collider>())
        {
            foreach (Collider boxCol in boxColliders)
            {
                if (boxCol != null)
                    Physics.IgnoreCollision(toyCol, boxCol, passThrough);
            }
        }
    }

    private GameObject FindToyRoot(Transform t)
    {
        while (t != null)
        {
            if (t.CompareTag(toyTag))
                return t.gameObject;

            t = t.parent;
        }

        return null;
    }

    void OnDrawGizmosSelected()
    {
        Vector3 target = dropPoint != null ? dropPoint.position : transform.position + Vector3.up * dropHeight;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(target, 0.1f);
        Gizmos.DrawLine(target, transform.position);
    }
}