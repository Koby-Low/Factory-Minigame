using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

// The factory's UI (blockout, built in code):
//  - Top centre: money, total earned, earnings per second, customer satisfaction (level + meter)
//  - Left: a sidebar you can fold away, with
//      Store tab: what you can buy right now (click to select, then click in the factory to place)
//      Upgrades tab: one entry per type of thing in your factory (all conveyor belts share one, etc.)
//  - A small menu when you click something in the factory: Upgrades / Move / Sell
//  - A "toy check" screen while you carry a toy: its body parts in green (fine), orange (reduced) or red (missing)
//  - Short messages at the top and a hint at the bottom
[RequireComponent(typeof(UIDocument))]
public class FactoryUI : MonoBehaviour
{
    public static FactoryUI Instance { get; private set; }

    private VisualElement root, sidebar, openButton, content, toastBox, satisfactionFill, menu, toyPanel, toyPartsArea;
    private Label moneyLabel, totalLabel, epsLabel, levelLabel, hintLabel, toyTitle, toyInfo;
    private Button storeTab, upgradesTab;
    private bool showingStore = true;
    private bool sidebarOpen = true;

    // Upgrades tab: which type is open, and which one of them was clicked in the factory (for its own settings)
    private string selectedGroup;
    private FactoryComponent selectedInstance;
    private bool storeDirty = true, upgradesDirty = true;
    private float refreshTimer;

    private Label detailStatus;
    private readonly List<(Upgrade upgrade, Label info, Button buy)> upgradeRows = new List<(Upgrade, Label, Button)>();
    private readonly List<(ShopItem item, Button button)> storeRows = new List<(ShopItem, Button)>();
    private Button leverButton;

    private FactoryComponent menuTarget;
    // The selected thing (tinted blue, its menu open). Only a selected thing can be dragged to move it.
    public FactoryComponent MenuTarget => menuTarget;
    private Toy shownToy;

    private static readonly Color Panel = new Color(0.09f, 0.09f, 0.11f, 0.93f);
    private static readonly Color Row = new Color(0.17f, 0.17f, 0.2f, 1f);
    private static readonly Color RowSelected = new Color(0.2f, 0.42f, 0.7f, 1f);
    private static readonly Color Muted = new Color(0.65f, 0.65f, 0.7f, 1f);
    private static readonly Color Fine = new Color(0.25f, 0.8f, 0.35f);
    private static readonly Color ReducedColour = new Color(1f, 0.6f, 0.1f);
    private static readonly Color DamagedColour = new Color(0.9f, 0.15f, 0.12f);

    void Awake()
    {
        Instance = this;
    }

    void OnEnable()
    {
        BuildLayout();
    }

    void Start()
    {
        if (Shop.Instance != null)
        {
            Shop.Instance.Changed += MarkDirty;
            Shop.Instance.ItemUnlocked += item => Toast($"New in the store: {item.displayName}!");
        }
        if (Economy.Instance != null)
        {
            Economy.Instance.LevelChanged += (oldLevel, newLevel) =>
                Toast(newLevel > oldLevel ? $"Customers are happier! Satisfaction level {newLevel}: boxes earn more."
                                          : $"Customers are unhappy... Satisfaction level {newLevel}: boxes earn less.");
        }
        FactoryComponent.ListChanged += MarkDirty;
    }

    void OnDestroy()
    {
        FactoryComponent.ListChanged -= MarkDirty;
        if (Shop.Instance != null) Shop.Instance.Changed -= MarkDirty;
    }

    private void MarkDirty()
    {
        storeDirty = true;
        upgradesDirty = true;
    }

    // ---------- Public ----------

    // Fraction of the screen width covered by the sidebar (the camera keeps the player in the rest)
    public float SidebarFraction
    {
        get
        {
            if (!sidebarOpen || sidebar == null || root == null || root.panel == null) return 0f;
            float total = root.worldBound.width;
            return total > 1f ? Mathf.Clamp01(sidebar.worldBound.width / total) : 0f;
        }
    }

    public bool IsPointerOverUI(Vector2 screenPosition)
    {
        if (root == null || root.panel == null) return false;
        VisualElement picked = root.panel.Pick(ScreenToPanel(screenPosition));
        return picked != null;
    }

    // Opens the Upgrades tab on this type of component (and this one's own settings)
    public void Select(FactoryComponent component)
    {
        if (component == null) return;
        if (BuildController.Instance != null) BuildController.Instance.Cancel();
        selectedGroup = component.GroupName;
        selectedInstance = component;
        showingStore = false;
        SetSidebar(true);
        UpdateTabs();
    }

    public void Toast(string message)
    {
        if (toastBox == null) return;
        var label = MakeLabel(message, 15, true);
        label.style.backgroundColor = new Color(0f, 0f, 0f, 0.75f);
        label.style.paddingLeft = label.style.paddingRight = 12;
        label.style.paddingTop = label.style.paddingBottom = 6;
        label.style.marginBottom = 4;
        Round(label, 6);
        label.pickingMode = PickingMode.Ignore;
        toastBox.Add(label);
        while (toastBox.childCount > 4) toastBox.RemoveAt(0);
        label.schedule.Execute(() => label.RemoveFromHierarchy()).StartingIn(2800);
    }

    // ---------- Menu for something in the factory ----------

    public void ShowMenu(FactoryComponent component, Vector2 screenPosition)
    {
        if (component == null || menu == null) return;
        HideMenu();
        menuTarget = component;
        Highlight.Set(component.MoveParts(), Highlight.Selected);
        menu.Clear();

        menu.Add(MakeLabel(component.DisplayName, 14, true));
        AddMenuButton("Upgrades", () => { Select(component); HideMenu(); });
        if (component is Sorter) AddMenuButton("Sorter settings", () => { Select(component); HideMenu(); });
        if (component is ConveyorLine line)
            AddMenuButton(line.Running ? "Stop this line" : "Start this line", () => { line.ToggleRunning(); HideMenu(); });
        if (component.CanMove && component is GridBuilding turnable)
        {
            // Two turn buttons side by side; the menu (and the selection) stays open so you can keep turning
            var turnRow = new VisualElement();
            turnRow.style.flexDirection = FlexDirection.Row;
            turnRow.style.marginTop = 3;
            // Swapped on purpose: playing, "left" turned the wrong way round
            var left = MakeButton("\u00AB Turn left", () => BuildController.Instance.TryRotate(turnable, clockwise: true));
            var right = MakeButton("Turn right \u00BB", () => BuildController.Instance.TryRotate(turnable, clockwise: false));
            left.style.flexGrow = right.style.flexGrow = 1;
            left.style.marginRight = 3;
            turnRow.Add(left);
            turnRow.Add(right);
            menu.Add(turnRow);
        }
        if (component.CanMove)
            AddMenuButton("Move", () =>
            {
                Vector2Int cell = component is GridBuilding b ? b.Cell
                                : component is ConveyorMachine m ? m.Tile.Cell
                                : component is ConveyorLine l && l.Tiles.Count > 0 ? l.Tiles[0].Cell : Vector2Int.zero;
                HideMenu();
                BuildController.Instance.BeginMove(component, cell, false);
            });
        if (component.CanRemove)
        {
            var sell = AddMenuButton($"Sell (+€{component.Refund:0.##})", () =>
            {
                if (selectedInstance == component) selectedInstance = null;
                component.Remove();
                HideMenu();
                upgradesDirty = true;
            });
            sell.style.backgroundColor = new Color(0.45f, 0.15f, 0.15f);
        }

        Vector2 p = ScreenToPanel(screenPosition);
        menu.style.left = p.x + 12;
        menu.style.top = p.y - 10;
        menu.style.display = DisplayStyle.Flex;
    }

    public void HideMenu()
    {
        if (menu != null) menu.style.display = DisplayStyle.None;
        if (menuTarget != null) Highlight.Set(menuTarget.MoveParts(), null);
        menuTarget = null;
    }

    private Button AddMenuButton(string text, System.Action onClick)
    {
        var b = MakeButton(text, onClick);
        b.style.marginTop = 3;
        b.style.minWidth = 150;
        menu.Add(b);
        return b;
    }

    // ---------- Update ----------

    void Update()
    {
        if (root == null) return;

        Economy eco = Economy.Instance;
        if (eco != null)
        {
            moneyLabel.text = $"€ {eco.Money:0.##}";
            totalLabel.text = $"Total earned: € {eco.TotalEarned:0.##}";
            epsLabel.text = $"Earnings: € {eco.EarningsPerSecond:0.00} / s";
            levelLabel.text = $"Customer satisfaction - level {eco.SatisfactionLevel}  ({eco.SatisfactionMeter:0}/100)";
            satisfactionFill.style.width = Length.Percent(Mathf.Clamp(eco.SatisfactionMeter, 0f, 100f));
        }

        BuildController build = BuildController.Instance;
        hintLabel.text = build != null && build.IsPlacing ? build.Hint : PlayerHands.HoverHint;
        hintLabel.style.display = string.IsNullOrEmpty(hintLabel.text) ? DisplayStyle.None : DisplayStyle.Flex;

        if (menuTarget == null && menu.style.display == DisplayStyle.Flex) HideMenu();   // it was sold or destroyed
        UpdateToyPanel();

        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer > 0f && !storeDirty && !upgradesDirty) return;
        refreshTimer = 0.2f;

        if (!sidebarOpen) return;
        if (showingStore)
        {
            if (storeDirty) BuildStore();
            RefreshStore();
        }
        else
        {
            if (upgradesDirty) BuildUpgrades();
            RefreshUpgrades();
        }
    }

    // ---------- Layout ----------

    private void BuildLayout()
    {
        var doc = GetComponent<UIDocument>();
        root = doc.rootVisualElement;
        root.Clear();
        root.pickingMode = PickingMode.Ignore;
        root.style.flexGrow = 1;

        BuildHud();
        BuildSidebar();

        // Messages (under the stats) and hint (bottom)
        toastBox = new VisualElement { pickingMode = PickingMode.Ignore };
        toastBox.style.position = Position.Absolute;
        toastBox.style.top = 90; toastBox.style.left = 0; toastBox.style.right = 0;
        toastBox.style.alignItems = Align.Center;
        root.Add(toastBox);

        hintLabel = MakeLabel("", 15, true);
        hintLabel.pickingMode = PickingMode.Ignore;
        hintLabel.style.position = Position.Absolute;
        hintLabel.style.bottom = 18; hintLabel.style.left = 340; hintLabel.style.right = 10;
        hintLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        hintLabel.style.backgroundColor = new Color(0f, 0f, 0f, 0.6f);
        hintLabel.style.paddingTop = hintLabel.style.paddingBottom = 6;
        root.Add(hintLabel);

        BuildToyPanel();

        menu = new VisualElement();
        menu.style.position = Position.Absolute;
        menu.style.backgroundColor = Panel;
        Pad(menu, 8);
        Round(menu, 6);
        menu.style.display = DisplayStyle.None;
        root.Add(menu);

        UpdateTabs();
    }

    // Money, total, earnings per second and satisfaction, top centre
    private void BuildHud()
    {
        var bar = new VisualElement { pickingMode = PickingMode.Ignore };
        bar.style.position = Position.Absolute;
        bar.style.top = 10; bar.style.left = 0; bar.style.right = 0;
        bar.style.alignItems = Align.Center;
        root.Add(bar);

        var hud = new VisualElement { pickingMode = PickingMode.Ignore };
        hud.style.flexDirection = FlexDirection.Row;
        hud.style.alignItems = Align.Center;
        hud.style.backgroundColor = Panel;
        Pad(hud, 10);
        hud.style.paddingLeft = hud.style.paddingRight = 18;
        Round(hud, 8);
        bar.Add(hud);

        moneyLabel = MakeLabel("€ 0", 30, true);
        moneyLabel.style.marginRight = 22;
        hud.Add(moneyLabel);

        var earnings = new VisualElement { pickingMode = PickingMode.Ignore };
        earnings.style.marginRight = 22;
        totalLabel = MakeLabel("Total earned: € 0", 14, false);
        epsLabel = MakeLabel("Earnings: € 0 / s", 13, false, Muted);
        earnings.Add(totalLabel);
        earnings.Add(epsLabel);
        hud.Add(earnings);

        var satisfaction = new VisualElement { pickingMode = PickingMode.Ignore };
        satisfaction.style.width = 260;
        levelLabel = MakeLabel("Customer satisfaction", 13, true);
        satisfaction.Add(levelLabel);
        var meter = new VisualElement { pickingMode = PickingMode.Ignore };
        meter.style.height = 12;
        meter.style.marginTop = 4;
        meter.style.backgroundColor = new Color(0.25f, 0.25f, 0.28f);
        satisfactionFill = new VisualElement { pickingMode = PickingMode.Ignore };
        satisfactionFill.style.height = Length.Percent(100);
        satisfactionFill.style.backgroundColor = new Color(0.3f, 0.8f, 0.4f);
        meter.Add(satisfactionFill);
        satisfaction.Add(meter);
        hud.Add(satisfaction);

        foreach (var l in hud.Query<Label>().ToList()) l.pickingMode = PickingMode.Ignore;
    }

    // The foldable sidebar with the Store and Upgrades tabs
    private void BuildSidebar()
    {
        sidebar = new VisualElement();
        sidebar.style.position = Position.Absolute;
        sidebar.style.left = 0; sidebar.style.top = 0; sidebar.style.bottom = 0;
        sidebar.style.width = 330;
        sidebar.style.backgroundColor = Panel;
        Pad(sidebar, 12);
        root.Add(sidebar);

        var header = new VisualElement();
        header.style.flexDirection = FlexDirection.Row;
        storeTab = MakeButton("Store", () => SwitchTab(true));
        upgradesTab = MakeButton("Upgrades", () => SwitchTab(false));
        storeTab.style.flexGrow = upgradesTab.style.flexGrow = 1;
        var fold = MakeButton("<", () => SetSidebar(false));
        fold.style.width = 34;
        fold.style.marginLeft = 6;
        header.Add(storeTab);
        header.Add(upgradesTab);
        header.Add(fold);
        sidebar.Add(header);

        var scroll = new ScrollView(ScrollViewMode.Vertical);
        scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        scroll.style.flexGrow = 1;
        scroll.style.marginTop = 8;
        content = scroll.contentContainer;
        sidebar.Add(scroll);

        openButton = MakeButton("Store / Upgrades  >", () => SetSidebar(true));
        openButton.style.position = Position.Absolute;
        openButton.style.left = 10; openButton.style.top = 10;
        openButton.style.paddingLeft = openButton.style.paddingRight = 12;
        openButton.style.display = DisplayStyle.None;
        root.Add(openButton);
    }

    private void SetSidebar(bool open)
    {
        sidebarOpen = open;
        if (sidebar == null) return;
        sidebar.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
        openButton.style.display = open ? DisplayStyle.None : DisplayStyle.Flex;
        if (!open && BuildController.Instance != null && BuildController.Instance.Selected != null) BuildController.Instance.Cancel();
        if (hintLabel != null) hintLabel.style.left = open ? 340 : 10;
        storeDirty = upgradesDirty = true;
    }

    // Going to another tab stops building whatever was selected in the store
    private void SwitchTab(bool store)
    {
        if (BuildController.Instance != null && BuildController.Instance.Selected != null) BuildController.Instance.Cancel();
        showingStore = store;
        UpdateTabs();
    }

    private void UpdateTabs()
    {
        if (storeTab == null) return;
        storeTab.style.backgroundColor = showingStore ? RowSelected : Row;
        upgradesTab.style.backgroundColor = showingStore ? Row : RowSelected;
        storeDirty = upgradesDirty = true;
        refreshTimer = 0f;
    }

    // ---------- Store ----------

    private void BuildStore()
    {
        storeDirty = false;
        content.Clear();
        storeRows.Clear();
        if (Shop.Instance == null) return;

        content.Add(MakeLabel("Click an item, then click in the factory to buy and place it.", 12, false, Muted));

        foreach (ShopItem item in Shop.Instance.Items)
        {
            if (!item.unlocked || item.SoldOut) continue;
            ShopItem captured = item;
            string price = item.kind == PlaceKind.Conveyor ? $"€{item.price:0.##} per tile, €{item.bendPrice:0.##} per bend" : $"€{item.price:0.##}";
            var button = MakeButton($"{item.displayName}   {price}\n{item.description}", () =>
            {
                if (BuildController.Instance != null) BuildController.Instance.Select(captured);
                storeDirty = true;
            });
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.style.whiteSpace = WhiteSpace.Normal;
            button.style.minHeight = 48;
            button.style.marginTop = 4;
            content.Add(button);
            storeRows.Add((item, button));
        }
    }

    private void RefreshStore()
    {
        Economy eco = Economy.Instance;
        ShopItem current = BuildController.Instance != null ? BuildController.Instance.Selected : null;
        foreach (var (item, button) in storeRows)
        {
            bool affordable = eco == null || eco.CanAfford(item.price);
            button.SetEnabled(affordable || item == current);   // can't pick what you can't pay for
            button.style.backgroundColor = item == current ? RowSelected : Row;
            button.style.color = affordable ? Color.white : Muted;
        }
    }

    // ---------- Upgrades ----------

    private void BuildUpgrades()
    {
        upgradesDirty = false;
        content.Clear();
        upgradeRows.Clear();
        detailStatus = null;
        leverButton = null;

        // One entry per type of thing in the factory; the boxes first
        var groups = FactoryComponent.All.Where(c => c != null)
            .GroupBy(c => c.GroupName)
            .OrderBy(g => g.First() is BoxPile ? 0 : 1)
            .ThenBy(g => g.Key)
            .ToList();

        if (selectedGroup != null && !groups.Any(g => g.Key == selectedGroup)) { selectedGroup = null; selectedInstance = null; }
        if (selectedInstance == null) selectedInstance = null;   // drops a destroyed one

        if (selectedGroup != null) BuildDetail(groups.First(g => g.Key == selectedGroup).ToList());
        else content.Add(MakeLabel("Pick something below, or click it in the factory.", 12, false, Muted));

        var header = MakeLabel("Your factory", 15, true);
        header.style.marginTop = 14;
        content.Add(header);

        foreach (var g in groups)
        {
            string key = g.Key;
            int count = g.Count();
            var button = MakeButton(count > 1 ? $"{key}  ({count})" : key, () =>
            {
                selectedGroup = key;
                selectedInstance = null;
                upgradesDirty = true;
                refreshTimer = 0f;
            });
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.style.marginTop = 2;
            button.style.backgroundColor = key == selectedGroup ? RowSelected : Row;
            content.Add(button);
        }
    }

    private void BuildDetail(List<FactoryComponent> members)
    {
        FactoryComponent first = members[0];
        var box = new VisualElement();
        box.style.backgroundColor = Row;
        Pad(box, 8);
        content.Add(box);

        box.Add(MakeLabel(first.GroupName + (members.Count > 1 ? $"  ({members.Count} in the factory)" : ""), 18, true));
        if (members.Count > 1 && first.Upgrades.Count > 0) box.Add(MakeLabel("Upgrades count for all of them.", 11, false, Muted));

        // Shared upgrades
        if (first.Upgrades.Count == 0) box.Add(MakeLabel("No upgrades for this.", 12, false, Muted));
        foreach (Upgrade u in first.Upgrades)
        {
            Upgrade captured = u;
            var info = MakeLabel("", 13, false);
            info.style.marginTop = 8;
            var buy = MakeButton("", () =>
            {
                if (!captured.TryBuy()) Toast(captured.IsMaxed ? "Already at the highest level." : "Not enough money.");
                refreshTimer = 0f;
            });
            box.Add(info);
            box.Add(buy);
            upgradeRows.Add((u, info, buy));
        }

        // The one that was clicked in the factory: its status and own settings
        FactoryComponent instance = selectedInstance != null && selectedInstance.GroupName == first.GroupName ? selectedInstance : (members.Count == 1 ? first : null);
        if (instance != null)
        {
            var title = MakeLabel(members.Count > 1 ? instance.DisplayName : "Status", 13, true);
            title.style.marginTop = 12;
            box.Add(title);
            detailStatus = MakeLabel(instance.Status, 12, false, Muted);
            box.Add(detailStatus);

            if (instance is ConveyorLine line)
            {
                leverButton = MakeButton("", () => { line.ToggleRunning(); refreshTimer = 0f; });
                leverButton.style.marginTop = 6;
                box.Add(leverButton);
            }
            if (instance is Sorter sorter) BuildSorterSettings(box, sorter);
            selectedInstance = instance;
        }
        else if (first is Sorter)
        {
            box.Add(MakeLabel("Click a sorter in the factory to change its settings.", 11, false, Muted));
        }
    }

    private void BuildSorterSettings(VisualElement box, Sorter sorter)
    {
        var title = MakeLabel("Which boxes go out of each exit", 13, true);
        title.style.marginTop = 10;
        box.Add(title);
        box.Add(MakeLabel("Boxes without a scanner stamp count as Good.", 11, false, Muted));

        for (int exit = 0; exit < 3; exit++)
        {
            int capturedExit = exit;
            string connected = sorter.IsExitConnected(exit) ? "" : " (nothing connected)";
            var exitLabel = MakeLabel(Sorter.ExitName(exit) + connected, 12, true);
            exitLabel.style.marginTop = 6;
            box.Add(exitLabel);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            for (int k = 0; k < 3; k++)
            {
                var kind = (Sorter.Kind)k;
                var toggle = new Toggle(Sorter.KindNames[k]) { value = sorter.GetRule(capturedExit, kind) };
                toggle.style.marginRight = 8;
                toggle.labelElement.style.minWidth = 0;
                toggle.labelElement.style.color = Color.white;
                toggle.RegisterValueChangedCallback(evt => sorter.SetRule(capturedExit, kind, evt.newValue));
                row.Add(toggle);
            }
            box.Add(row);
        }
    }

    private void RefreshUpgrades()
    {
        if (selectedInstance != null && detailStatus != null) detailStatus.text = selectedInstance.Status;

        Economy eco = Economy.Instance;
        foreach (var (u, info, buy) in upgradeRows)
        {
            info.text = $"{u.Name}: level {u.Level}/{u.MaxLevel}   ({u.Describe?.Invoke(u.Level)})";
            if (u.IsMaxed)
            {
                buy.text = "Maxed";
                buy.SetEnabled(false);
            }
            else
            {
                bool affordable = eco == null || eco.CanAfford(u.Cost);
                buy.text = $"Upgrade to level {u.Level + 1}: €{u.Cost:0.##}   ->  {u.Describe?.Invoke(u.Level + 1)}";
                buy.SetEnabled(affordable);
                buy.style.color = affordable ? Color.white : Muted;
            }
        }

        if (leverButton != null && selectedInstance is ConveyorLine line)
            leverButton.text = line.Running ? "Stop this line (and the lines connected to it)" : "Start this line (and the lines connected to it)";
    }

    // ---------- Toy check screen ----------

    private void BuildToyPanel()
    {
        toyPanel = new VisualElement { pickingMode = PickingMode.Ignore };
        toyPanel.style.position = Position.Absolute;
        toyPanel.style.right = 16; toyPanel.style.top = 90;
        toyPanel.style.width = 220;
        toyPanel.style.backgroundColor = Panel;
        Pad(toyPanel, 10);
        Round(toyPanel, 8);
        toyPanel.style.display = DisplayStyle.None;
        root.Add(toyPanel);

        toyTitle = MakeLabel("", 15, true);
        toyInfo = MakeLabel("", 12, false, Muted);
        toyTitle.pickingMode = toyInfo.pickingMode = PickingMode.Ignore;
        toyPanel.Add(toyTitle);
        toyPanel.Add(toyInfo);

        toyPartsArea = new VisualElement { pickingMode = PickingMode.Ignore };
        toyPartsArea.style.width = 200;
        toyPartsArea.style.height = 220;
        toyPartsArea.style.marginTop = 8;
        toyPartsArea.style.backgroundColor = new Color(0.14f, 0.14f, 0.17f);
        toyPanel.Add(toyPartsArea);
    }

    private void UpdateToyPanel()
    {
        GameObject held = PlayerHands.HeldObject;
        Toy toy = held != null ? held.GetComponent<Toy>() : null;
        if (toy == null || toy.Definition == null)
        {
            toyPanel.style.display = DisplayStyle.None;
            shownToy = null;
            return;
        }
        toyPanel.style.display = DisplayStyle.Flex;
        if (toy == shownToy) return;
        shownToy = toy;

        toyTitle.text = toy.Definition.toyName;
        switch (toy.Quality)
        {
            case ToyQuality.Golden: toyInfo.text = "GOLDEN - worth a lot more!"; break;
            case ToyQuality.Reduced: toyInfo.text = "Small defect (orange)"; break;
            case ToyQuality.Damaged: toyInfo.text = "Part missing (red)!"; break;
            default: toyInfo.text = "Looks fine"; break;
        }

        toyPartsArea.Clear();
        ToyDefinition.Part[] parts = toy.Definition.parts;
        for (int i = 0; i < parts.Length; i++)
        {
            PartCondition condition = i < toy.Parts.Length ? toy.Parts[i] : PartCondition.Fine;
            Rect r = parts[i].screenRect;
            var part = new VisualElement { pickingMode = PickingMode.Ignore };
            part.style.position = Position.Absolute;
            part.style.left = Length.Percent(r.x * 100f);
            part.style.top = Length.Percent(r.y * 100f);
            part.style.width = Length.Percent(r.width * 100f);
            part.style.height = Length.Percent(r.height * 100f);
            part.style.backgroundColor = condition == PartCondition.Damaged ? DamagedColour : condition == PartCondition.Reduced ? ReducedColour : Fine;
            Round(part, 4);
            var name = MakeLabel(parts[i].name, 9, true, new Color(0f, 0f, 0f, 0.8f));
            name.pickingMode = PickingMode.Ignore;
            name.style.unityTextAlign = TextAnchor.MiddleCenter;
            name.style.flexGrow = 1;
            part.Add(name);
            toyPartsArea.Add(part);
        }
    }

    // ---------- Helpers ----------

    private Vector2 ScreenToPanel(Vector2 screenPosition)
    {
        return RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));
    }

    private static void Pad(VisualElement e, float p)
    {
        e.style.paddingLeft = e.style.paddingRight = e.style.paddingTop = e.style.paddingBottom = p;
    }

    private static void Round(VisualElement e, float r)
    {
        e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
    }

    private static Label MakeLabel(string text, int size, bool bold, Color? colour = null)
    {
        var label = new Label(text);
        label.style.fontSize = size;
        label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
        label.style.color = colour ?? Color.white;
        label.style.whiteSpace = WhiteSpace.Normal;
        return label;
    }

    private static Button MakeButton(string text, System.Action onClick)
    {
        var button = new Button(onClick) { text = text };
        button.style.backgroundColor = Row;
        button.style.color = Color.white;
        button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 0;
        button.style.paddingTop = button.style.paddingBottom = 6;
        button.style.marginLeft = button.style.marginRight = 0;
        return button;
    }
}
