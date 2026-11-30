using System;
using System.Collections.Generic;
using UnityEngine;

// The factory floor as a grid. Everything that's built takes up one cell.
// The floor is split into areas (the starting hall, the expansion); only unlocked areas can be built on.
public class FactoryGrid : MonoBehaviour
{
    public static FactoryGrid Instance { get; private set; }

    [Serializable]
    public class Area
    {
        public string name = "Hall";
        [Tooltip("The cells of this area (x, z, width, depth).")]
        public RectInt cells = new RectInt(0, 0, 16, 12);
        public bool unlocked = true;
        [Tooltip("Switched off when this area is unlocked (e.g. the wall between the halls).")]
        public GameObject[] removeWhenUnlocked = new GameObject[0];
    }

    [SerializeField] private float cellSize = 2.5f;
    [Tooltip("World position of the corner of cell (0, 0). The floor is at this height.")]
    [SerializeField] private Vector3 origin = Vector3.zero;
    [SerializeField] private List<Area> areas = new List<Area>();

    public float CellSize => cellSize;
    public float FloorY => origin.y;
    public event Action AreasChanged;

    // What's built in each cell (a building, a conveyor tile, a chute's bin, ...)
    private readonly Dictionary<Vector2Int, Component> occupants = new Dictionary<Vector2Int, Component>();

    void Awake()
    {
        Instance = this;
    }

    // ---------- Cells and positions ----------

    public Vector3 CellCenter(Vector2Int cell)
    {
        return origin + new Vector3((cell.x + 0.5f) * cellSize, 0f, (cell.y + 0.5f) * cellSize);
    }

    public Vector2Int WorldToCell(Vector3 world)
    {
        Vector3 local = world - origin;
        return new Vector2Int(Mathf.FloorToInt(local.x / cellSize), Mathf.FloorToInt(local.z / cellSize));
    }

    // Where the mouse points at the floor
    public bool ScreenToCell(Camera cam, Vector2 screenPos, out Vector2Int cell, out Vector3 world)
    {
        Ray ray = cam.ScreenPointToRay(screenPos);
        Plane floor = new Plane(Vector3.up, new Vector3(0f, origin.y, 0f));
        if (floor.Raycast(ray, out float distance))
        {
            world = ray.GetPoint(distance);
            cell = WorldToCell(world);
            return true;
        }
        world = Vector3.zero;
        cell = default;
        return false;
    }

    // ---------- Areas ----------

    public bool IsBuildable(Vector2Int cell)
    {
        foreach (Area a in areas)
        {
            if (a.unlocked && a.cells.Contains(cell)) return true;
        }
        return false;
    }

    public bool IsFree(Vector2Int cell) => IsBuildable(cell) && !occupants.ContainsKey(cell);

    public bool HasLockedArea
    {
        get
        {
            foreach (Area a in areas) if (!a.unlocked) return true;
            return false;
        }
    }

    // Unlocks the next locked area (the factory expansion)
    public bool UnlockNextArea()
    {
        foreach (Area a in areas)
        {
            if (a.unlocked) continue;
            a.unlocked = true;
            foreach (GameObject go in a.removeWhenUnlocked)
                if (go != null) go.SetActive(false);
            AreasChanged?.Invoke();
            return true;
        }
        return false;
    }

    // The world-space floor rectangle (x/z) of all unlocked areas, for the camera
    public Rect UnlockedWorldRect()
    {
        bool any = false;
        Rect r = new Rect();
        foreach (Area a in areas)
        {
            if (!a.unlocked) continue;
            Rect ar = new Rect(origin.x + a.cells.x * cellSize, origin.z + a.cells.y * cellSize,
                               a.cells.width * cellSize, a.cells.height * cellSize);
            if (!any) { r = ar; any = true; }
            else r = Rect.MinMaxRect(Mathf.Min(r.xMin, ar.xMin), Mathf.Min(r.yMin, ar.yMin),
                                     Mathf.Max(r.xMax, ar.xMax), Mathf.Max(r.yMax, ar.yMax));
        }
        return r;
    }

    // ---------- Occupancy ----------

    public void Occupy(Vector2Int cell, Component who) => occupants[cell] = who;

    public void Release(Vector2Int cell, Component who)
    {
        if (occupants.TryGetValue(cell, out Component current) && current == who)
            occupants.Remove(cell);
    }

    public Component GetOccupant(Vector2Int cell)
    {
        occupants.TryGetValue(cell, out Component c);
        return c;
    }

    public T Get<T>(Vector2Int cell) where T : class
    {
        return GetOccupant(cell) as T;
    }

    void OnDrawGizmos()
    {
        foreach (Area a in areas)
        {
            Gizmos.color = a.unlocked ? new Color(0f, 1f, 0.4f, 0.6f) : new Color(1f, 0.5f, 0f, 0.6f);
            Vector3 size = new Vector3(a.cells.width * cellSize, 0.05f, a.cells.height * cellSize);
            Vector3 center = origin + new Vector3((a.cells.x + a.cells.width * 0.5f) * cellSize, 0f, (a.cells.y + a.cells.height * 0.5f) * cellSize);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
