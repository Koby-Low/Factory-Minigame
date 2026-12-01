using System;
using System.Collections.Generic;
using UnityEngine;

public class Upgrade
{
    public string Name;
    public int Level;
    public int MaxLevel;
    public float BaseCost;
    public float CostGrowth;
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

public static class UpgradeGroups
{
    private static Dictionary<string, List<Upgrade>> groups = new Dictionary<string, List<Upgrade>>();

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

public abstract class FactoryComponent : MonoBehaviour
{
    public static readonly List<FactoryComponent> All = new List<FactoryComponent>();

    [SerializeField] private string displayName = "Machine";

    public string DisplayName { get => displayName; set => displayName = value; }
    public virtual string GroupName => displayName;
    public float PaidPrice { get; set; }

    private List<Upgrade> upgrades;
    public IReadOnlyList<Upgrade> Upgrades => upgrades ??= UpgradeGroups.Get(GroupName, CreateUpgrades);
    protected virtual List<Upgrade> CreateUpgrades() => new List<Upgrade>();
    protected int UpgradeLevel(int index) => index < Upgrades.Count ? Upgrades[index].Level : 0;

    public virtual bool CanRemove => true;
    public virtual bool CanMove => true;
    public float Refund => Mathf.Floor(PaidPrice * 0.5f);

    public virtual string Status => "";

    protected virtual void OnEnable() => All.Add(this);

    protected virtual void OnDisable() => All.Remove(this);

    public void Remove()
    {
        if (!CanRemove) return;
        if (Refund > 0f && Economy.Instance != null) Economy.Instance.AddMoney(Refund);
        OnRemoved();
        Destroy(gameObject);
    }

    protected virtual void OnRemoved() { }

    public virtual bool Owns(Component occupant) => occupant == this;

    public virtual List<Transform> MoveParts() => new List<Transform> { transform };
}

public abstract class GridBuilding : FactoryComponent
{
    public Vector2Int Cell { get; private set; }
    public Dir Facing { get; private set; }

    public virtual void Place(Vector2Int cell, Dir facing) => SetCell(cell, facing);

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
    }

    protected override void OnRemoved()
    {
        if (FactoryGrid.Instance != null) FactoryGrid.Instance.Release(Cell, this);
    }
}

public interface IItemReceiver
{
    bool CanReceive(ConveyorItem item, Dir fromSide);
    void Receive(ConveyorItem item);
}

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

public static class Highlight
{
    public static readonly Color Selected = new Color(0.15f, 0.5f, 1f);
    public static readonly Color Invalid = new Color(1f, 0.25f, 0.2f);

    public static void Set(IEnumerable<Transform> parts, Color? colour)
    {
        var block = new MaterialPropertyBlock();
        foreach (Transform part in parts)
        {
            if (part == null) continue;
            foreach (Renderer r in part.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (r.GetComponentInParent<Box>() != null) continue;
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
    }
}
