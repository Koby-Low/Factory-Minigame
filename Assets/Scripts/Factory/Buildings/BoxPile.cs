using System.Collections.Generic;
using UnityEngine;

// The pile of empty boxes in the corner. Free and endless: click it to take a box.
// Also holds the "Box quality" upgrade: better boxes get damaged less on the conveyor (shown by their colour).
public class BoxPile : FactoryComponent
{
    public static BoxPile Instance { get; private set; }

    [SerializeField] private Box boxPrefab;

    [Header("Box quality tiers (index 0 = basic box)")]
    [SerializeField] private Color[] tierColours =
    {
        Color.white,
        new Color(0.55f, 0.75f, 1f),
        new Color(0.55f, 1f, 0.6f),
        new Color(0.85f, 0.6f, 1f),
        new Color(1f, 0.85f, 0.35f),
    };
    [Tooltip("Multiplies the damage chance, per tier.")]
    [SerializeField] private float[] tierDamageMultiplier = { 1f, 0.7f, 0.5f, 0.35f, 0.2f };

    public int Tier => Mathf.Min(UpgradeLevel(0), tierColours.Length - 1);
    public override bool CanRemove => false;
    public override bool CanMove => false;
    public override string Status => $"New boxes are tier {Tier + 1} (damage chance x{tierDamageMultiplier[Tier]:0.00})";

    void Awake()
    {
        Instance = this;
        DisplayName = "Boxes";
    }

    protected override List<Upgrade> CreateUpgrades() => new List<Upgrade>
    {
        new Upgrade("Box quality", tierColours.Length - 1, 100f, 2.2f,
            level => $"tier {level + 1}: damage chance x{tierDamageMultiplier[Mathf.Min(level, tierDamageMultiplier.Length - 1)]:0.00}"),
    };

    public Box TakeBox(Vector3 position)
    {
        if (boxPrefab == null) return null;
        Box box = Instantiate(boxPrefab, position, Quaternion.identity);
        ApplyTier(box);
        return box;
    }

    public void ApplyTier(Box box)
    {
        int t = Mathf.Clamp(Tier, 0, tierColours.Length - 1);
        box.SetTier(t, tierColours[t], tierDamageMultiplier[Mathf.Min(t, tierDamageMultiplier.Length - 1)]);
    }
}
