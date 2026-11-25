using UnityEngine;

// The camera high above the player, looking down from slightly behind. The player can't control it.
//  - It follows the player smoothly and keeps them in the middle of the screen (the part the sidebar doesn't cover).
//  - It can follow the player all the way to the walls, so every part of the factory can be seen. It always stays
//    inside the (tall) walls itself.
//  - It tilts more straight down when the player is near the front wall (the one nearest the camera), so that
//    wall doesn't hide the player, and less when the player walks to the back.
//  - It turns a little left/right with where the player is across the factory.
[RequireComponent(typeof(Camera))]
public class FactoryCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [Tooltip("Distance from the player.")]
    [SerializeField] private float distance = 28f;
    [Tooltip("Tilt (degrees down from horizontal) with the player at the front wall / at the back wall.")]
    [SerializeField] private float pitchAtFront = 80f;
    [SerializeField] private float pitchAtBack = 65f;
    [Tooltip("Turn left/right (degrees) with the player at the left / right wall.")]
    [SerializeField] private float yawRange = 8f;
    [Tooltip("Seconds the camera takes to catch up with the player. Lower = follows more tightly.")]
    [SerializeField] private float smoothTime = 0.15f;

    [Header("Walls")]
    [Tooltip("Off: the camera always keeps the player in the middle, right up to the walls.\nOn: it stops early so the view never shows anything outside the walls.")]
    [SerializeField] private bool keepViewInsideWalls = false;
    [Tooltip("Thickness of the outer walls, so the view can go up to their outside edge.")]
    [SerializeField] private float wallThickness = 0.6f;
    [Tooltip("The camera itself always stays this far inside the walls (the walls are taller than the camera).")]
    [SerializeField] private float insideMargin = 1f;

    private Camera cam;
    private Vector3 focus;
    private Vector3 focusVelocity;
    private bool initialised;

    public Transform Target { get => target; set => target = value; }

    void Awake()
    {
        cam = GetComponent<Camera>();
    }

    void LateUpdate()
    {
        if (target == null || FactoryGrid.Instance == null) return;

        Rect area = FactoryGrid.Instance.UnlockedWorldRect();
        Vector3 wanted = new Vector3(target.position.x, FactoryGrid.Instance.FloorY, target.position.z);
        // The middle of the view never goes past the walls
        wanted.x = Mathf.Clamp(wanted.x, area.xMin, area.xMax);
        wanted.z = Mathf.Clamp(wanted.z, area.yMin, area.yMax);

        if (!initialised) { focus = wanted; initialised = true; }
        focus = Vector3.SmoothDamp(focus, wanted, ref focusVelocity, smoothTime);

        Vector3 f = focus;
        Pose(f, area);
        if (keepViewInsideWalls)
        {
            // Twice: the tilt depends on where it looks, and the wall clamp moves where it looks
            for (int pass = 0; pass < 2; pass++)
            {
                f = ClampViewToWalls(f, area);
                Pose(f, area);
            }
        }
    }

    // Places the camera so `focus` is in the middle of the visible part of the screen
    private void Pose(Vector3 focus, Rect area)
    {
        float nx = Mathf.InverseLerp(area.xMin, area.xMax, focus.x) * 2f - 1f;   // -1 left .. 1 right
        float nz = Mathf.InverseLerp(area.yMin, area.yMax, focus.z);              // 0 front .. 1 back
        float pitch = Mathf.Lerp(pitchAtFront, pitchAtBack, nz);
        float yaw = nx * yawRange;

        // The camera sits behind the player; near the front wall it looks more straight down so it stays inside
        float behind = focus.z - (area.yMin + insideMargin);
        float horizontal = distance * Mathf.Cos(pitch * Mathf.Deg2Rad);
        if (horizontal > behind)
            pitch = behind <= 0f ? 89.9f : Mathf.Max(pitch, Mathf.Acos(Mathf.Clamp01(behind / distance)) * Mathf.Rad2Deg);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);

        // Keep the player in the middle of the part of the screen the sidebar doesn't cover
        float left = LeftEdge;
        if (left > 0f)
        {
            Plane floor = new Plane(Vector3.up, new Vector3(0f, FactoryGrid.Instance.FloorY, 0f));
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f + left * 0.5f, 0.5f, 0f));
            if (floor.Raycast(ray, out float d))
            {
                Vector3 shift = focus - ray.GetPoint(d);
                shift.y = 0f;
                transform.position += shift;
            }
        }

        // Never outside the walls (they're taller than the camera, so it would only see wall)
        Vector3 p = transform.position;
        p.x = Mathf.Clamp(p.x, area.xMin + insideMargin, area.xMax - insideMargin);
        p.z = Mathf.Clamp(p.z, area.yMin + insideMargin, area.yMax - insideMargin);
        transform.position = p;
    }

    // Left edge of the visible game area (0 = screen edge, more when the sidebar covers part of it)
    private float LeftEdge => FactoryUI.Instance != null ? FactoryUI.Instance.SidebarFraction : 0f;

    // Moves the look point so the whole view of the floor stays inside the outside edge of the walls
    private Vector3 ClampViewToWalls(Vector3 focus, Rect area)
    {
        Plane floor = new Plane(Vector3.up, new Vector3(0f, FactoryGrid.Instance.FloorY, 0f));
        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Ray ray = cam.ViewportPointToRay(new Vector3(i % 2 == 0 ? LeftEdge : 1f, i / 2, 0f));
            if (!floor.Raycast(ray, out float d)) return focus;
            Vector3 p = ray.GetPoint(d);
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
        }

        float left = area.xMin - wallThickness, right = area.xMax + wallThickness;
        float front = area.yMin - wallThickness, back = area.yMax + wallThickness;

        float shiftX = 0f, shiftZ = 0f;
        if (maxX - minX >= right - left) shiftX = (left + right) * 0.5f - (minX + maxX) * 0.5f;
        else if (minX < left) shiftX = left - minX;
        else if (maxX > right) shiftX = right - maxX;

        if (maxZ - minZ >= back - front) shiftZ = (front + back) * 0.5f - (minZ + maxZ) * 0.5f;
        else if (minZ < front) shiftZ = front - minZ;
        else if (maxZ > back) shiftZ = back - maxZ;

        return focus + new Vector3(shiftX, 0f, shiftZ);
    }
}
