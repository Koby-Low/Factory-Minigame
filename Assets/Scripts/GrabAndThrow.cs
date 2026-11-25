using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class GrabAndThrow : MonoBehaviour
{
    [SerializeField] private Transform holdPoint;          // child of the camera / CameraTarget, ~0.8 m in front
    [SerializeField] private Transform cameraTransform;    // the main camera (for aiming and throw direction)
    [SerializeField] private float throwForce = 8f;

    [Header("Aiming (first person)")]
    [Tooltip("Objects you look at within this range are picked up first. Falls back to the trigger if nothing is aimed at.")]
    [SerializeField] private float grabRange = 2.5f;
    [SerializeField] private LayerMask grabMask = ~0;

    [Header("Toys (ragdolls)")]
    [SerializeField] private string toyTag = "Toy";        // must match the tag on the toy prefab's root
    [Tooltip("Optional: a separate hold point for toys (child of the camera). Leave empty to use Hold Point + Toy Height Offset.")]
    [SerializeField] private Transform toyHoldPoint;
    [Tooltip("How much higher (metres) toys are held than other objects. Only used when Toy Hold Point is empty.")]
    [SerializeField] private float toyHeightOffset = 0.3f;
    [Tooltip("How hard the held body part is pulled to the hold point. Higher = stiffer hold.")]
    [SerializeField] private float pullStrength = 15f;
    [Tooltip("Speed given to every body part of a thrown toy.")]
    [SerializeField] private float toyThrowSpeed = 6f;
    [Tooltip("Drop the toy if it gets stuck this far away from the hold point.")]
    [SerializeField] private float maxHoldDistance = 3f;

    [Header("Boxes")]
    [SerializeField] private string boxTag = "Box";
    [Tooltip("How far you can aim at the desk to place a box on it.")]
    [SerializeField] private float placeRange = 3f;

    // The object currently held by the player (other scripts, like Box, check this)
    public static GameObject HeldObject { get; private set; }

    private GameObject nearbyObject;
    private Rigidbody nearbyBody;      // the exact body part that entered the trigger

    private GameObject heldObject;
    private Rigidbody heldBody;        // for toys: the body part being held
    private bool holdingToy;
    private bool holdingBox;
    private List<Collider> heldBoxColliders = new List<Collider>();

    private Collider[] playerColliders;

    void Awake()
    {
        // Used to stop held objects from bumping into the player
        playerColliders = GetComponentsInChildren<Collider>();
    }

    // Press once to pick up, press again to throw (or place a box on the desk when aiming at it)
    public void Interact(InputAction.CallbackContext context)
    {
        if (!context.performed)
            return;

        if (heldObject == null)
        {
            PickUp();
        }
        else
        {
            Throw();
        }
    }

    // Optional second action (e.g. Q): put the held object down without throwing it
    public void Drop(InputAction.CallbackContext context)
    {
        if (!context.performed || heldObject == null)
            return;

        Release(false);
    }

    void PickUp()
    {
        // 1. Prefer what the player is looking at, 2. otherwise what is inside the trigger
        GameObject target;
        Rigidbody targetBody;

        if (!TryGetAimedObject(out target, out targetBody))
        {
            target = nearbyObject;
            targetBody = nearbyBody;
        }

        if (target == null)
            return;

        nearbyObject = null;
        nearbyBody = null;
        heldObject = target;
        HeldObject = target;

        if (target.CompareTag(toyTag))
        {
            // Ragdoll: hold only the grabbed body part, the rest dangles with physics
            holdingToy = true;
            heldBody = targetBody != null ? targetBody : target.GetComponentInChildren<Rigidbody>();
            SetCollisionWithPlayer(heldObject, false);
            return;
        }

        if (target.CompareTag(boxTag))
        {
            PickUpBox(target);
            return;
        }

        // Regular objects (PickUp, Crop): original behaviour
        Rigidbody rb = heldObject.GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        Collider col = heldObject.GetComponent<Collider>();

        if (col != null)
            col.enabled = false;

        heldObject.transform.SetParent(holdPoint);
        heldObject.transform.localPosition = Vector3.zero;
        heldObject.transform.localRotation = Quaternion.identity;
    }

    void PickUpBox(GameObject boxObject)
    {
        holdingBox = true;

        Rigidbody rb = boxObject.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        // Switch off the box body's colliders while carrying (open flaps keep theirs and swing along)
        Box box = boxObject.GetComponent<Box>();
        heldBoxColliders = box != null ? box.GetSolidColliders() : new List<Collider>(boxObject.GetComponents<Collider>());

        foreach (Collider col in heldBoxColliders)
        {
            if (!col.isTrigger) col.enabled = false;
        }

        SetCollisionWithPlayer(boxObject, false);

        boxObject.transform.SetParent(holdPoint);
        boxObject.transform.localPosition = Vector3.zero;
    }

    void Throw()
    {
        Release(true);
    }

    // Lets go of whatever is held. throwIt = false just drops it.
    void Release(bool throwIt)
    {
        Vector3 direction = cameraTransform != null ? cameraTransform.forward : transform.forward;

        if (holdingToy)
        {
            if (throwIt)
            {
                // Give every body part the same speed so the whole toy flies together
                foreach (Rigidbody part in heldObject.GetComponentsInChildren<Rigidbody>())
                {
                    part.AddForce(direction * toyThrowSpeed, ForceMode.VelocityChange);
                }
            }

            StartCoroutine(RestoreCollisionLater(heldObject, 0.4f));
            ClearHeld();
            return;
        }

        if (holdingBox)
        {
            ReleaseBox(throwIt, direction);
            return;
        }

        // Regular objects: original behaviour, now thrown where the camera looks
        heldObject.transform.SetParent(null);

        Rigidbody rb = heldObject.GetComponent<Rigidbody>();
        Collider col = heldObject.GetComponent<Collider>();

        if (col != null)
            col.enabled = true;

        if (rb != null)
        {
            rb.isKinematic = false;
            if (throwIt)
                rb.AddForce(direction * throwForce, ForceMode.Impulse);
        }

        ClearHeld();
    }

    void ReleaseBox(bool throwIt, Vector3 direction)
    {
        GameObject boxObject = heldObject;
        Box box = boxObject.GetComponent<Box>();
        Rigidbody rb = boxObject.GetComponent<Rigidbody>();

        boxObject.transform.SetParent(null);

        foreach (Collider col in heldBoxColliders)
        {
            if (col != null) col.enabled = true;
        }

        if (TryGetDeskPlacement(box, out Vector3 placePosition, out Quaternion placeRotation))
        {
            // Aiming at the desk: stand the box neatly on top, where the player aimed
            boxObject.transform.SetPositionAndRotation(placePosition, placeRotation);
            Physics.SyncTransforms();

            if (rb != null)
            {
                rb.isKinematic = false;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
        else if (rb != null)
        {
            // Anywhere else: drop or throw it
            rb.isKinematic = false;
            if (throwIt)
                rb.AddForce(direction * throwForce, ForceMode.Impulse);
        }

        StartCoroutine(RestoreCollisionLater(boxObject, 0.4f));
        ClearHeld();
    }

    void LateUpdate()
    {
        // The held box may have been destroyed (e.g. it touched the incinerator)
        if (holdingBox && heldObject == null)
        {
            ClearHeld();
            return;
        }

        // Keep a carried box upright, facing the same way as the player
        if (holdingBox && heldObject != null && cameraTransform != null)
        {
            heldObject.transform.rotation = Quaternion.Euler(0f, cameraTransform.eulerAngles.y, 0f);
        }
    }

    void FixedUpdate()
    {
        if (!holdingToy)
            return;

        // The toy may have been destroyed while held (e.g. incinerator)
        if (heldObject == null || heldBody == null)
        {
            ClearHeld();
            return;
        }

        Vector3 toyTarget = toyHoldPoint != null
            ? toyHoldPoint.position
            : holdPoint.position + Vector3.up * toyHeightOffset;

        Vector3 toHoldPoint = toyTarget - heldBody.position;

        if (toHoldPoint.magnitude > maxHoldDistance)
        {
            // Stuck behind something: let go
            SetCollisionWithPlayer(heldObject, true);
            ClearHeld();
            return;
        }

        heldBody.linearVelocity = toHoldPoint * pullStrength;   // use .velocity in Unity 2022 or older
        heldBody.angularVelocity *= 0.5f;                       // calm the spinning a bit
    }

    void OnTriggerEnter(Collider other)
    {
        GameObject pickable = FindPickable(other.transform);

        if (pickable != null && pickable != heldObject)
        {
            nearbyObject = pickable;
            nearbyBody = other.attachedRigidbody;
        }
    }

    void OnTriggerExit(Collider other)
    {
        bool sameBody = nearbyBody != null && other.attachedRigidbody == nearbyBody;

        if (sameBody || other.gameObject == nearbyObject)
        {
            nearbyObject = null;
            nearbyBody = null;
        }
    }

    // ---------- helpers ----------

    bool TryGetAimedObject(out GameObject obj, out Rigidbody body)
    {
        obj = null;
        body = null;

        if (cameraTransform == null)
            return false;

        Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, grabRange, grabMask, QueryTriggerInteraction.Ignore))
        {
            obj = FindPickable(hit.collider.transform);
            body = hit.rigidbody;
        }

        return obj != null;
    }

    bool TryGetDeskPlacement(Box box, out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;

        if (cameraTransform == null)
            return false;

        // Find the first thing the camera looks at, ignoring the held box itself (its flaps)
        RaycastHit[] hits = Physics.RaycastAll(cameraTransform.position, cameraTransform.forward,
                                               placeRange, grabMask, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (heldObject != null && hit.collider.transform.IsChildOf(heldObject.transform))
                continue;

            DeskSurface desk = hit.collider.GetComponentInParent<DeskSurface>();
            if (desk == null)
                return false; // looking at something else first

            Vector2 halfExtents = box != null ? box.HalfExtentsXZ : new Vector2(0.25f, 0.25f);
            float bottomOffset = box != null ? box.BottomOffset : 0f;

            position = desk.GetPlacementPosition(hit.point, halfExtents, bottomOffset);
            rotation = desk.GetPlacementRotation();
            return true;
        }

        return false;
    }

    // Walks up from the hit collider to the object carrying a pickable tag.
    // Needed for ragdolls and boxes: the ray or trigger hits an arm or a flap, but the tag sits on the root.
    GameObject FindPickable(Transform t)
    {
        while (t != null)
        {
            if (t.CompareTag(toyTag) || t.CompareTag(boxTag) || t.CompareTag("PickUp") || t.CompareTag("Crop"))
                return t.gameObject;

            t = t.parent;
        }

        return null;
    }

    void SetCollisionWithPlayer(GameObject obj, bool collide)
    {
        if (obj == null) return;

        foreach (Collider objCol in obj.GetComponentsInChildren<Collider>())
        {
            foreach (Collider playerCol in playerColliders)
            {
                if (playerCol != null)
                    Physics.IgnoreCollision(objCol, playerCol, !collide);
            }
        }
    }

    IEnumerator RestoreCollisionLater(GameObject obj, float delay)
    {
        yield return new WaitForSeconds(delay);
        SetCollisionWithPlayer(obj, true);
    }

    void ClearHeld()
    {
        heldObject = null;
        HeldObject = null;
        heldBody = null;
        holdingToy = false;
        holdingBox = false;
        heldBoxColliders.Clear();
    }
}