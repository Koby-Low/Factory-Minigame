using System;
using System.Collections.Generic;
using UnityEngine;

public enum PlaceKind
{
    Conveyor,
    Building,
    OnConveyor,
    AtChute,
}

[Serializable]
public class ShopItem
{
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

public class Shop : MonoBehaviour
{
    public static Shop Instance { get; private set; }

    [SerializeField] private List<ShopItem> items = new List<ShopItem>();

    public IReadOnlyList<ShopItem> Items => items;

    void Awake()
    {
        Instance = this;
    }

    public void RegisterPurchase(ShopItem item) => item.timesBought++;

    [ContextMenu("Add 10000 money")]
    private void AddTestMoney()
    {
        if (Economy.Instance != null) Economy.Instance.AddMoney(10000f);
    }
}
