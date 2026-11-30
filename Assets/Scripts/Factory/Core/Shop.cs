using System;
using System.Collections.Generic;
using UnityEngine;

public enum PlaceKind
{
    Conveyor,     // click and drag a line of conveyor tiles
    Building,     // placed on a free cell (shipping point, shredder, chute)
    OnConveyor,   // placed on top of a straight conveyor tile (splitter, merger, scanner, sorter)
    AtChute,      // placed where a chute drops its toys (automatic boxer)
    Expansion,    // bought straight away, nothing to place (factory expansion)
}

[Serializable]
public class ShopItem
{
    public string id = "item";
    public string displayName = "Item";
    [TextArea] public string description = "";
    public PlaceKind kind = PlaceKind.Building;
    [Tooltip("Price. For conveyors: per straight tile.")]
    public float price = 100f;
    [Tooltip("Conveyors only: price of a tile with a bend.")]
    public float bendPrice = 0f;
    public GameObject prefab;
    [Tooltip("The picture on its card in the store.")]
    public Texture2D icon;
    [Tooltip("0 = in the store from the start. Higher stages unlock later, one stage at a time; items with the same stage unlock together.")]
    public int unlockStage;
    [Tooltip("How many times it can be bought. 0 = no limit.")]
    public int maxPurchases = 0;

    [NonSerialized] public bool unlocked;
    [NonSerialized] public int timesBought;

    public bool SoldOut => maxPurchases > 0 && timesBought >= maxPurchases;
}

// The store: what can be bought, and the (hidden) unlock progression.
//
// Unlocking works like this, and the player never sees it:
//  1. Wait until at least half of the items currently in the store have been bought at least once.
//  2. Take a snapshot of the earnings per second at that moment.
//  3. Once the player has earned (snapshot x 300) more since then, the next stage of items appears in the store.
public class Shop : MonoBehaviour
{
    public static Shop Instance { get; private set; }

    [SerializeField] private List<ShopItem> items = new List<ShopItem>();

    [Header("Unlocking")]
    [Tooltip("The next item unlocks after earning (earnings per second at the snapshot) x this.")]
    [SerializeField] private float unlockSecondsOfEarnings = 300f;
    [Tooltip("Fraction of the unlocked items that must have been bought before the snapshot is taken.")]
    [Range(0f, 1f)] [SerializeField] private float boughtFractionNeeded = 0.5f;

    public IReadOnlyList<ShopItem> Items => items;
    public event Action Changed;
    public event Action<ShopItem> ItemUnlocked;

    // Hidden progression state
    private bool hasSnapshot;
    private float snapshotEarningsPerSecond;
    private float earnedAtSnapshot;
    private float nextCheck;

    void Awake()
    {
        Instance = this;
        foreach (ShopItem item in items) item.unlocked = item.unlockStage <= 0;
    }

    public ShopItem Find(string id) => items.Find(i => i.id == id);

    public void RegisterPurchase(ShopItem item)
    {
        item.timesBought++;
        Changed?.Invoke();
    }

    void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 1f;
        CheckUnlock();
    }

    // The lowest stage that still has locked items, or -1
    private int NextStage()
    {
        int stage = int.MaxValue;
        foreach (ShopItem i in items) if (!i.unlocked) stage = Mathf.Min(stage, i.unlockStage);
        return stage == int.MaxValue ? -1 : stage;
    }

    private void UnlockStage(int stage)
    {
        foreach (ShopItem i in items)
        {
            if (i.unlocked || i.unlockStage != stage) continue;
            i.unlocked = true;
            ItemUnlocked?.Invoke(i);
        }
        hasSnapshot = false;
        Changed?.Invoke();
    }

    private void CheckUnlock()
    {
        int nextStage = NextStage();
        if (nextStage < 0 || Economy.Instance == null) return;
        Economy eco = Economy.Instance;

        if (!hasSnapshot)
        {
            int unlockedCount = 0, boughtCount = 0;
            foreach (ShopItem i in items)
            {
                if (!i.unlocked) continue;
                unlockedCount++;
                if (i.timesBought > 0) boughtCount++;
            }

            if (boughtCount < Mathf.CeilToInt(unlockedCount * boughtFractionNeeded)) return;
            if (eco.EarningsPerSecond <= 0f) return;   // nothing to measure yet

            hasSnapshot = true;
            snapshotEarningsPerSecond = eco.EarningsPerSecond;
            earnedAtSnapshot = eco.TotalEarned;
            return;
        }

        if (eco.TotalEarned - earnedAtSnapshot >= snapshotEarningsPerSecond * unlockSecondsOfEarnings)
            UnlockStage(nextStage);
    }

    // For testing in the editor: right-click the Shop component
    [ContextMenu("Unlock next stage now")]
    private void UnlockNextNow()
    {
        int stage = NextStage();
        if (stage >= 0) UnlockStage(stage);
    }

    [ContextMenu("Unlock everything now")]
    private void UnlockAllNow()
    {
        foreach (ShopItem i in items) i.unlocked = true;
        Changed?.Invoke();
    }

    [ContextMenu("Add 10000 money")]
    private void AddTestMoney()
    {
        if (Economy.Instance != null) Economy.Instance.AddMoney(10000f);
    }
}
