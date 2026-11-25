using UnityEngine;

// Put this on the desk (the object with the desk's Box Collider).
// Boxes placed while aiming at the desk stand upright on top of it,
// at the spot you aimed at, but never hanging over the edge.
[RequireComponent(typeof(BoxCollider))]
public class DeskSurface : MonoBehaviour
{
    [Tooltip("Keep boxes at least this far (metres) from the desk edge.")]
    [SerializeField] private float edgeMargin = 0.02f;

    private BoxCollider deskCollider;

    void Awake()
    {
        deskCollider = GetComponent<BoxCollider>();
    }

    // Returns where a box should stand, given the point the player aimed at
    public Vector3 GetPlacementPosition(Vector3 aimedPoint, Vector2 boxHalfExtents, float boxBottomOffset)
    {
        // Work in the desk's own space, so this also works for scaled or rotated desks
        Vector3 local = transform.InverseTransformPoint(aimedPoint);
        Vector3 half = deskCollider.size * 0.5f;
        Vector3 center = deskCollider.center;
        Vector3 scale = transform.lossyScale;

        // Box size and margin converted from metres to desk-local units
        float marginX = (boxHalfExtents.x + edgeMargin) / Mathf.Abs(scale.x);
        float marginZ = (boxHalfExtents.y + edgeMargin) / Mathf.Abs(scale.z);

        local.x = ClampInside(local.x, center.x - half.x + marginX, center.x + half.x - marginX, center.x);
        local.z = ClampInside(local.z, center.z - half.z + marginZ, center.z + half.z - marginZ, center.z);
        local.y = center.y + half.y; // top of the desk

        Vector3 topPoint = transform.TransformPoint(local);
        return topPoint + Vector3.up * (boxBottomOffset + 0.005f);
    }

    // Boxes stand straight, lined up with the desk
    public Quaternion GetPlacementRotation()
    {
        return Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
    }

    private float ClampInside(float value, float min, float max, float fallback)
    {
        // If the box is wider than the desk, just centre it
        if (min > max) return fallback;
        return Mathf.Clamp(value, min, max);
    }
}