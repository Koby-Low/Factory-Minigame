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
    [Tooltip("How many times it can be bought. 0 = no limit.")]
    public int maxPurchases = 0;

    [NonSerialized] public int timesBought;

    public bool SoldOut => maxPurchases > 0 && timesBought >= maxPurchases;
}

// The store: everything that can be bought. Everything is in the store from the start; the store (StoreUI) shows
// it cheapest first, with what you can't afford yet in grey.
public class Shop : MonoBehaviour
{
    public static Shop Instance { get; private set; }

    [SerializeField] private List<ShopItem> items = new List<ShopItem>();

    public IReadOnlyList<ShopItem> Items => items;

    void Awake()
    {
        Instance = this;
    }

    public ShopItem Find(string id) => items.Find(i => i.id == id);

    public void RegisterPurchase(ShopItem item) => item.timesBought++;

    // For testing in the editor: right-click the Shop component
    [ContextMenu("Add 10000 money")]
    private void AddTestMoney()
    {
        if (Economy.Instance != null) Economy.Instance.AddMoney(10000f);
    }
}
