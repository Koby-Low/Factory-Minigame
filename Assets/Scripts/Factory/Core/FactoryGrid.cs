using System.Collections.Generic;
using UnityEngine;

// The factory floor as a grid. Everything that's built takes up one cell, inside the hall.
public class FactoryGrid : MonoBehaviour
{
    public static FactoryGrid Instance { get; private set; }

    [SerializeField] private float cellSize = 2.5f;
    [Tooltip("World position of the corner of cell (0, 0). The floor is at this height.")]
    [SerializeField] private Vector3 origin = Vector3.zero;
    [Tooltip("The cells you can build on (x, z, width, depth).")]
    [SerializeField] private RectInt hall = new RectInt(0, 0, 16, 12);

    public float CellSize => cellSize;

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

    // ---------- Building space ----------

    public bool IsBuildable(Vector2Int cell) => hall.Contains(cell);

    public bool IsFree(Vector2Int cell) => IsBuildable(cell) && !occupants.ContainsKey(cell);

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
}
