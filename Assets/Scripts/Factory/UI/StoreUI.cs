using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

// The store panel (Game.uxml), opened with the Store button. Two tabs:
//  - Store: a card per item (StoreCard.uxml): picture, name, price, what it does, and BUY. Cards you can't afford
//    yet are grey, and the cheapest come first. Buying starts placing it (BuildController) and closes the panel.
//  - Upgrades: a row per upgrade (UpgradeRow.uxml) of every kind of thing in your factory. Upgrades are shared:
//    upgrading belt speed speeds up every belt.
public class StoreUI : MonoBehaviour
{
    public static StoreUI Instance { get; private set; }

    [SerializeField] private VisualTreeAsset cardTemplate;
    [SerializeField] private VisualTreeAsset upgradeRowTemplate;

    private VisualElement panel, storeList, upgradeList;
    private Button storeTab, upgradesTab;
    private bool showingUpgrades;
    private float refreshTimer;
    // The BUY buttons on screen, so their text can follow the money without rebuilding the cards
    private readonly List<(VisualElement card, Button button, ShopItem item)> itemButtons = new List<(VisualElement, Button, ShopItem)>();
    private readonly List<(Button button, Upgrade upgrade)> upgradeButtons = new List<(Button, Upgrade)>();

    public bool IsOpen => panel.style.display == DisplayStyle.Flex;

    void Awake()
    {
        Instance = this;
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        panel = root.Q<VisualElement>("store-panel");
        storeList = root.Q<VisualElement>("store-list");
        upgradeList = root.Q<VisualElement>("upgrade-list");
        storeTab = root.Q<Button>("store-tab");
        upgradesTab = root.Q<Button>("upgrades-tab");

        storeTab.clicked += () => ShowTab(false);
        upgradesTab.clicked += () => ShowTab(true);
        root.Q<Button>("store-close-button").clicked += Close;
        panel.style.display = DisplayStyle.None;
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open(false);
    }

    public void Open(bool upgrades)
    {
        BuildController.Instance.Cancel();
        MachineMenu.Instance.Hide();
        panel.style.display = DisplayStyle.Flex;
        ShowTab(upgrades);
    }

    public void Close() => panel.style.display = DisplayStyle.None;

    private void ShowTab(bool upgrades)
    {
        showingUpgrades = upgrades;
        storeTab.EnableInClassList("tab--active", !upgrades);
        upgradesTab.EnableInClassList("tab--active", upgrades);
        storeList.style.display = upgrades ? DisplayStyle.None : DisplayStyle.Flex;
        upgradeList.style.display = upgrades ? DisplayStyle.Flex : DisplayStyle.None;
        if (upgrades) BuildUpgrades();
        else BuildStore();
    }

    // Twice a second while open: the buttons follow the money ("TOO EXPENSIVE" until you can pay)
    void Update()
    {
        if (!IsOpen) return;
        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer > 0f) return;
        refreshTimer = 0.5f;
        foreach (var (card, button, item) in itemButtons) UpdateBuyButton(card, button, item);
        foreach (var (button, upgrade) in upgradeButtons) UpdateUpgradeButton(button, upgrade);
    }

    // ---------- Store tab ----------

    private void BuildStore()
    {
        storeList.Clear();
        itemButtons.Clear();
        foreach (ShopItem item in Shop.Instance.Items.OrderBy(i => i.price))   // cheapest first
        {
            VisualElement card = cardTemplate.Instantiate();
            card.Q<Label>("card-name").text = item.displayName;
            card.Q<Label>("card-price").text = item.kind == PlaceKind.Conveyor ? $"{item.price:0} €/tile" : $"{item.price:0} €";
            card.Q<Label>("card-description").text = item.description;
            card.Q<Label>("card-count").text = item.maxPurchases > 0 ? $"{item.timesBought}/{item.maxPurchases}" : "";
            if (item.icon != null) card.Q<VisualElement>("card-image").style.backgroundImage = item.icon;

            Button buy = card.Q<Button>("card-buy");
            UpdateBuyButton(card, buy, item);
            ShopItem chosen = item;
            buy.clicked += () => { Close(); BuildController.Instance.Select(chosen); };
            itemButtons.Add((card, buy, item));
            storeList.Add(card);
        }
    }

    // Grey (and no BUY) while you can't afford it or it's sold out
    private static void UpdateBuyButton(VisualElement card, Button buy, ShopItem item)
    {
        bool affordable = Economy.Instance.CanAfford(item.price);
        buy.text = item.SoldOut ? "SOLD OUT" : affordable ? "BUY" : "TOO EXPENSIVE";
        buy.SetEnabled(affordable && !item.SoldOut);
        card.Q<VisualElement>(className: "card").EnableInClassList("card--grey", !affordable || item.SoldOut);
    }

    // ---------- Upgrades tab ----------

    private void BuildUpgrades()
    {
        upgradeList.Clear();
        upgradeButtons.Clear();
        var groups = new List<string>();
        foreach (FactoryComponent c in FactoryComponent.All)
        {
            if (groups.Contains(c.GroupName) || c.Upgrades.Count == 0) continue;
            groups.Add(c.GroupName);
            foreach (Upgrade upgrade in c.Upgrades) upgradeList.Add(MakeRow(c.GroupName, upgrade));
        }
        if (groups.Count == 0) upgradeList.Add(new Label("Build something first: upgrades are for the things in your factory."));
    }

    private VisualElement MakeRow(string group, Upgrade upgrade)
    {
        VisualElement row = upgradeRowTemplate.Instantiate();
        row.Q<Label>("upgrade-name").text = $"{group}: {upgrade.Name}";
        row.Q<Label>("upgrade-level").text = $"Level {upgrade.Level}/{upgrade.MaxLevel}";
        row.Q<Label>("upgrade-effect").text = upgrade.IsMaxed
            ? upgrade.Describe(upgrade.Level)
            : $"{upgrade.Describe(upgrade.Level)}  →  {upgrade.Describe(upgrade.Level + 1)}";

        Button buy = row.Q<Button>("upgrade-buy");
        UpdateUpgradeButton(buy, upgrade);
        buy.clicked += () => { if (upgrade.TryBuy()) BuildUpgrades(); };
        upgradeButtons.Add((buy, upgrade));
        return row;
    }

    private static void UpdateUpgradeButton(Button buy, Upgrade upgrade)
    {
        buy.text = upgrade.IsMaxed ? "MAX" : $"{upgrade.Cost:0} €";
        buy.SetEnabled(!upgrade.IsMaxed && Economy.Instance.CanAfford(upgrade.Cost));
    }
}
