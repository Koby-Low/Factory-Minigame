using UnityEngine;
using UnityEngine.UIElements;

// The small menu that opens next to the mouse when you click a machine or belt (Game.uxml). The selected thing is
// tinted blue while it's open; only a selected thing can be dragged to move it (PlayerHands).
// Buttons: Upgrades (the store's Upgrades tab), Move, Turn left / Turn right (buildings), Sell. A sorter also shows
// which kinds of teacup go out of each exit.
public class MachineMenu : MonoBehaviour
{
    public static MachineMenu Instance { get; private set; }

    private VisualElement menu, turnRow, sorterRules;
    private Label title, status;
    private Button moveButton, turnLeftButton, turnRightButton, sellButton;

    public FactoryComponent Target { get; private set; }

    void Awake()
    {
        Instance = this;
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        menu = root.Q<VisualElement>("machine-menu");
        title = root.Q<Label>("menu-title");
        status = root.Q<Label>("menu-status");
        turnRow = root.Q<VisualElement>("menu-turn-row");
        sorterRules = root.Q<VisualElement>("menu-sorter-rules");
        moveButton = root.Q<Button>("menu-move-button");
        turnLeftButton = root.Q<Button>("menu-turn-left-button");
        turnRightButton = root.Q<Button>("menu-turn-right-button");
        sellButton = root.Q<Button>("menu-sell-button");

        root.Q<Button>("menu-upgrades-button").clicked += () => { Hide(); StoreUI.Instance.Open(true); };
        moveButton.clicked += Move;
        turnLeftButton.clicked += () => Turn(false);
        turnRightButton.clicked += () => Turn(true);
        sellButton.clicked += Sell;
        menu.style.display = DisplayStyle.None;
    }

    // Opens the menu for this thing, next to the mouse (screen position, from the bottom left)
    public void Show(FactoryComponent target, Vector2 screenPosition)
    {
        Hide();
        if (target == null) return;
        Target = target;
        Highlight.Set(target.MoveParts(), Highlight.Selected);

        title.text = target.DisplayName;
        moveButton.style.display = target.CanMove ? DisplayStyle.Flex : DisplayStyle.None;
        turnRow.style.display = target is GridBuilding && target.CanMove ? DisplayStyle.Flex : DisplayStyle.None;
        sellButton.style.display = target.CanRemove ? DisplayStyle.Flex : DisplayStyle.None;
        sellButton.text = target.Refund > 0f ? $"Sell (+{target.Refund:0} €)" : "Remove";
        BuildSorterRules(target as Sorter);

        // Next to the mouse, in UI coordinates (they start at the top left)
        Vector2 panelPosition = RuntimePanelUtils.ScreenToPanel(menu.panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));
        menu.style.left = panelPosition.x + 16f;
        menu.style.top = panelPosition.y - 16f;
        menu.style.display = DisplayStyle.Flex;
    }

    public void Hide()
    {
        if (Target != null) Highlight.Set(Target.MoveParts(), null);
        Target = null;
        menu.style.display = DisplayStyle.None;
    }

    void Update()
    {
        if (menu.style.display == DisplayStyle.None) return;
        if (Target == null) { Hide(); return; }   // it was sold or destroyed
        status.text = Target.Status;
    }

    private void Move()
    {
        FactoryComponent target = Target;
        Hide();
        Vector2Int cell = FactoryGrid.Instance.WorldToCell(target.transform.position);
        if (target is ConveyorLine line && line.Tiles.Count > 0) cell = line.Tiles[0].Cell;
        BuildController.Instance.BeginMove(target, cell, false);
    }

    // The menu stays open, so you can keep turning
    private void Turn(bool clockwise)
    {
        if (Target is GridBuilding building && BuildController.Instance.TryRotate(building, clockwise))
            Highlight.Set(Target.MoveParts(), Highlight.Selected);
    }

    private void Sell()
    {
        FactoryComponent target = Target;
        Hide();
        target.Remove();
    }

    // A sorter: per exit, a toggle for each kind of teacup that goes out there
    private void BuildSorterRules(Sorter sorter)
    {
        sorterRules.Clear();
        sorterRules.style.display = sorter != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (sorter == null) return;

        for (int exit = 0; exit < 3; exit++)
        {
            var row = new VisualElement();
            row.AddToClassList("menu-row");
            string connected = sorter.IsExitConnected(exit) ? "" : " (no belt)";
            row.Add(new Label(Sorter.ExitName(exit) + connected));
            for (int k = 0; k < Sorter.KindNames.Length; k++)
            {
                int e = exit;
                var kind = (Sorter.Kind)k;
                var toggle = new Toggle(Sorter.KindNames[k]) { value = sorter.GetRule(e, kind) };
                toggle.RegisterValueChangedCallback(change => sorter.SetRule(e, kind, change.newValue));
                row.Add(toggle);
            }
            sorterRules.Add(row);
        }
    }
}
