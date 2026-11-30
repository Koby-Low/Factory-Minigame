using System;
using System.Collections.Generic;
using UnityEngine;

// One upgrade (e.g. "Belt speed", level 2 of 8). Upgrades are shared by every component of the same type:
// upgrading "Belt speed" upgrades all conveyor belts.
public class Upgrade
{
    public string Name;
    public int Level;
    public int MaxLevel;
    public float BaseCost;
    public float CostGrowth;
    // Short text for the effect at a level, e.g. "1.4 m/s"
    public Func<int, string> Describe;

    public Upgrade(string name, int maxLevel, float baseCost, float costGrowth, Func<int, string> describe)
    {
        Name = name;
        MaxLevel = maxLevel;
        BaseCost = baseCost;
        CostGrowth = costGrowth;
        Describe = describe;
    }

    public bool IsMaxed => Level >= MaxLevel;

    // A value that goes from atStart (level 0) to atMax (the last level), by the same factor every level.
    // Used for the speed upgrades, so the last levels make things extremely fast.
    public static float Curve(float atStart, float atMax, int level, int maxLevel) =>
        atStart * Mathf.Pow(atMax / atStart, Mathf.Clamp01(level / (float)Mathf.Max(1, maxLevel)));
    public float Cost => Mathf.Round(BaseCost * Mathf.Pow(CostGrowth, Level));

    public bool TryBuy()
    {
        if (IsMaxed || Economy.Instance == null || !Economy.Instance.TrySpend(Cost)) return false;
        Level++;
        return true;
    }
}

// The upgrades of each type of component (one list per group name, shared by all of them)
public static class UpgradeGroups
{
    private static Dictionary<string, List<Upgrade>> groups = new Dictionary<string, List<Upgrade>>();

    // Fresh upgrades every time Play mode starts
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAll() => groups = new Dictionary<string, List<Upgrade>>();

    public static List<Upgrade> Get(string group, Func<List<Upgrade>> create)
    {
        if (!groups.TryGetValue(group, out List<Upgrade> list))
        {
            list = create();
            groups[group] = list;
        }
        return list;
    }
}

// Anything in the factory you can click: buildings, machines, conveyor lines, the box pile.
// Components of the same type share one entry (and one set of upgrades) in the Upgrades tab.
public abstract class FactoryComponent : MonoBehaviour
{
    public static readonly List<FactoryComponent> All = new List<FactoryComponent>();
    public static event Action ListChanged;

    [SerializeField] private string displayName = "Machine";

    public string DisplayName { get => displayName; set => displayName = value; }
    // The shared entry in the Upgrades tab, e.g. "Conveyor belts"
    public virtual string GroupName => displayName;
    // What was paid for it (part is given back when it's sold). Starting equipment is free.
    public float PaidPrice { get; set; }
    public string ShopId { get; set; }

    private List<Upgrade> upgrades;
    public IReadOnlyList<Upgrade> Upgrades => upgrades ??= UpgradeGroups.Get(GroupName, CreateUpgrades);
    protected virtual List<Upgrade> CreateUpgrades() => new List<Upgrade>();
    protected int UpgradeLevel(int index) => index < Upgrades.Count ? Upgrades[index].Level : 0;

    public virtual bool CanRemove => true;
    public virtual bool CanMove => true;
    public float Refund => Mathf.Floor(PaidPrice * 0.5f);

    // Extra info about this one, shown in the Upgrades tab
    public virtual string Status => "";

    protected virtual void OnEnable()
    {
        All.Add(this);
        ListChanged?.Invoke();
    }

    protected virtual void OnDisable()
    {
        All.Remove(this);
        ListChanged?.Invoke();
    }

    // Sells it: removes it from the factory and gives part of the money back
    public void Remove()
    {
        if (!CanRemove) return;
        if (Refund > 0f && Economy.Instance != null) Economy.Instance.AddMoney(Refund);
        OnRemoved();
        Destroy(gameObject);
        if (ConveyorSystem.Instance != null) ConveyorSystem.Instance.RebuildNetworksSoon();
    }

    // Free up cells, drop items, ... before it's destroyed
    protected virtual void OnRemoved() { }

    // Does this component (or a part of it, like a line's tiles or a chute's bin) own that grid occupant?
    public virtual bool Owns(Component occupant) => occupant == this;

    // Everything that is selected and moves together with this (a belt: every belt connected to it)
    public virtual List<Transform> MoveParts() => new List<Transform> { transform };

    // Name labels lie flat and always read the same way, however the machine is turned
    protected void FaceLabelsUp()
    {
        foreach (TextMesh label in GetComponentsInChildren<TextMesh>())
            label.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
    }
}

// A building that takes up one grid cell and faces a direction
public abstract class GridBuilding : FactoryComponent
{
    public Vector2Int Cell { get; private set; }
    public Dir Facing { get; private set; }

    public virtual void Place(Vector2Int cell, Dir facing) => SetCell(cell, facing);

    // Moves it to another cell (the caller checked it's free)
    public virtual void MoveTo(Vector2Int cell, Dir facing)
    {
        FactoryGrid.Instance.Release(Cell, this);
        SetCell(cell, facing);
    }

    protected void SetCell(Vector2Int cell, Dir facing)
    {
        Cell = cell;
        Facing = facing;
        transform.SetPositionAndRotation(FactoryGrid.Instance.CellCenter(cell), facing.ToRotation());
        FactoryGrid.Instance.Occupy(cell, this);
        FaceLabelsUp();
    }

    protected override void OnRemoved()
    {
        if (FactoryGrid.Instance != null) FactoryGrid.Instance.Release(Cell, this);
    }
}

// A building that conveyors can deliver boxes to (shipping point, shredder)
public interface IItemReceiver
{
    bool CanReceive(ConveyorItem item, Dir fromSide);
    void Receive(ConveyorItem item);
}

// Something in the world you can click (lever, ...). Physical things need the player close by.
public interface IClickable
{
    bool NeedsReach { get; }
    void OnClicked();
}

// Physics layers: boxes, toys and conveyor belts go on "Items", which the player walks through
// (so boxes can't push the player around or lift them up).
public static class FactoryLayers
{
    public const string ItemsName = "Items";
    public const string PlayerName = "Player";

    public static int Items => LayerMask.NameToLayer(ItemsName);
    public static int Player => LayerMask.NameToLayer(PlayerName);

    public static void SetItemLayer(GameObject go)
    {
        int layer = Items;
        if (layer < 0) return;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }
}

// Tints things (selected = blue, can't go here = red) without touching their materials
public static class Highlight
{
    public static readonly Color Selected = new Color(0.15f, 0.5f, 1f);
    public static readonly Color Invalid = new Color(1f, 0.25f, 0.2f);

    // colour null = back to normal
    public static void Set(IEnumerable<Transform> parts, Color? colour)
    {
        var block = new MaterialPropertyBlock();
        foreach (Transform part in parts)
        {
            if (part == null) continue;
            foreach (Renderer r in part.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r.GetComponent<TextMesh>() != null || r.GetComponent<GrassPatch>() != null || r.GetComponent<NoHighlight>() != null) continue;
                if (r.GetComponentInParent<Box>() != null) continue;   // boxes keep their own tint
                if (colour.HasValue)
                {
                    Color own = r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : Color.white;
                    block.Clear();
                    block.SetColor("_BaseColor", Color.Lerp(own, colour.Value, 0.7f));
                    r.SetPropertyBlock(block);
                }
                else r.SetPropertyBlock(null);
            }
        }
        // Lever lamps use the same trick for their colour: give it back
        foreach (Transform part in parts)
            if (part != null)
                foreach (ConveyorLever lever in part.GetComponentsInChildren<ConveyorLever>(true))
                    if (lever.Line != null) lever.SetOn(lever.Line.Running);
    }
}
