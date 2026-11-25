using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Building and moving things in the factory.
//
// Building: select an item in the store (only if you can afford it), then click in the factory to buy and place it.
//  - Conveyor: click and drag from the start to the end cell (one bend at most). Each tile costs the tile price,
//    bends cost a bit more.
//  - Machines that go on a belt (splitter, merger, scanner, sorter): click a straight conveyor tile.
//  - Automatic boxer: click a chute's bin.
//  - Other buildings: click a free cell.
// If it can't go there (or you can't pay), building stops: select it in the store again to retry.
//
// Moving: drag something that's already built (or choose Move in its menu), and drop it where it should go.
// R turns it, right click or Esc stops.
public class BuildController : MonoBehaviour
{
    public static BuildController Instance { get; private set; }

    [SerializeField] private Camera cam;
    [SerializeField] private Material ghostValid;
    [SerializeField] private Material ghostInvalid;

    public ShopItem Selected { get; private set; }
    public FactoryComponent Moving { get; private set; }
    public bool IsPlacing => Selected != null || Moving != null;
    // Shown at the bottom of the screen while building
    public string Hint { get; private set; } = "";

    private Dir rotation = Dir.East;
    private bool dragging;
    private Vector2Int dragStart;
    // Moving: started by dragging (drop on release) or from the menu (drop on the next click)
    private bool moveByDrag;
    private Vector2Int moveGrabCell;
    private int ignoreClicksUntilFrame;
    private readonly List<GameObject> ghosts = new List<GameObject>();
    private int ghostsUsed;

    void Awake()
    {
        Instance = this;
        if (cam == null) cam = Camera.main;
    }

    // ---------- Starting / stopping ----------

    public void Select(ShopItem item)
    {
        if (item == null || item == Selected) { Cancel(); return; }
        float price = item.price;
        if (!Economy.Instance.CanAfford(price)) { Toast($"You can't afford the {item.displayName} yet."); return; }
        Cancel();
        if (item.kind == PlaceKind.Expansion) { BuyExpansion(item); return; }
        Selected = item;
        ignoreClicksUntilFrame = Time.frameCount + 1;   // the click on the store button isn't a placement
    }

    public void BeginMove(FactoryComponent component, Vector2Int grabCell, bool byDrag)
    {
        if (component == null || !component.CanMove) return;
        Cancel();
        Moving = component;
        moveByDrag = byDrag;
        moveGrabCell = grabCell;
        if (component is GridBuilding b) rotation = b.Facing;
        ignoreClicksUntilFrame = Time.frameCount + 1;
    }

    public void Cancel()
    {
        Selected = null;
        Moving = null;
        dragging = false;
        Hint = "";
        HideGhosts();
    }

    // Couldn't place it: tell the player and go back to normal
    private void Fail(string message)
    {
        Toast(message);
        Cancel();
    }

    void Update()
    {
        ghostsUsed = 0;
        if (!ReferenceEquals(Moving, null) && Moving == null) Cancel();   // what was being moved got destroyed
        if (!IsPlacing) { HideGhosts(); return; }

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        if ((kb != null && kb.escapeKey.wasPressedThisFrame) || mouse.rightButton.wasPressedThisFrame) { Cancel(); return; }
        if (kb != null && kb.rKey.wasPressedThisFrame) rotation = rotation.Clockwise();

        Vector2 screen = mouse.position.ReadValue();
        bool overUI = FactoryUI.Instance != null && FactoryUI.Instance.IsPointerOverUI(screen);
        if (overUI && !dragging && !moveByDrag) { HideGhosts(); return; }
        if (!FactoryGrid.Instance.ScreenToCell(cam, screen, out Vector2Int cell, out _)) { HideGhosts(); return; }

        bool clickedNow = mouse.leftButton.wasPressedThisFrame && Time.frameCount > ignoreClicksUntilFrame;

        if (Moving != null) UpdateMove(cell, mouse, clickedNow);
        else
        {
            switch (Selected.kind)
            {
                case PlaceKind.Conveyor: UpdateConveyor(cell, mouse, clickedNow); break;
                case PlaceKind.OnConveyor: UpdateOnConveyor(cell, clickedNow); break;
                case PlaceKind.AtChute: UpdateAtChute(cell, clickedNow); break;
                default: UpdateBuilding(cell, clickedNow); break;
            }
        }
        HideUnusedGhosts();
    }

    // ---------- Conveyors ----------

    private void UpdateConveyor(Vector2Int cell, Mouse mouse, bool clickedNow)
    {
        if (clickedNow) { dragging = true; dragStart = cell; }

        List<TileSpec> path = ConveyorSystem.PlanPath(dragging ? dragStart : cell, cell, rotation);
        bool valid = true;
        foreach (TileSpec s in path) if (!FactoryGrid.Instance.IsFree(s.cell)) valid = false;
        float cost = ConveyorLine.PriceOf(path, Selected);
        bool affordable = Economy.Instance.CanAfford(cost);

        foreach (TileSpec s in path) ShowGhost(s.cell, s.outSide, valid && affordable, 0.3f);
        Hint = HintFor(Selected, cost, valid ? (affordable ? "" : "Not enough money") : "Something is in the way");

        if (dragging && mouse.leftButton.wasReleasedThisFrame)
        {
            dragging = false;
            if (!valid) { Fail("Can't build a conveyor there: something is in the way."); return; }
            if (!Economy.Instance.TrySpend(cost)) { Fail("Not enough money for that conveyor."); return; }
            ConveyorLine line = ConveyorSystem.Instance.BuildLine(path);
            line.PaidPrice = cost;
            line.ShopId = Selected.id;
            Shop.Instance.RegisterPurchase(Selected);
            StopIfBroke();
        }
    }

    // ---------- Machines on a belt ----------

    private static string BeltProblem(ConveyorTile tile, ConveyorMachine ignore)
    {
        if (tile == null) return "It has to go on a conveyor belt";
        if (tile.Machine != null && tile.Machine != ignore) return "There's already a machine on that belt";
        if (!tile.IsStraight) return "It needs a straight piece of belt";
        return "";
    }

    private void UpdateOnConveyor(Vector2Int cell, bool clickedNow)
    {
        ConveyorTile tile = FactoryGrid.Instance.Get<ConveyorTile>(cell);
        string problem = BeltProblem(tile, null);
        bool valid = problem == "";
        ShowGhost(cell, tile != null ? tile.OutSide : rotation, valid, 1.2f);
        Hint = HintFor(Selected, Selected.price, problem);

        if (!clickedNow) return;
        if (!valid) { Fail(problem + "."); return; }
        if (!Pay(Selected)) return;

        var machine = Instantiate(Selected.prefab).GetComponent<ConveyorMachine>();
        machine.AttachTo(tile);
        Finish(machine);
    }

    // ---------- Automatic boxer ----------

    private void UpdateAtChute(Vector2Int cell, bool clickedNow)
    {
        FactoryChute chute = AutoBoxer.ChuteAt(cell);
        string problem = chute == null ? "It has to go on a chute's bin (where the toys fall)" : "";
        ShowGhost(cell, rotation, chute != null, 1.5f);
        Hint = HintFor(Selected, Selected.price, problem) + "   R: turn the output";

        if (!clickedNow) return;
        if (chute == null) { Fail(problem + "."); return; }
        if (!Pay(Selected)) return;

        var boxer = Instantiate(Selected.prefab).GetComponent<AutoBoxer>();
        boxer.AttachTo(chute, rotation);
        Finish(boxer);
    }

    // ---------- Buildings ----------

    private void UpdateBuilding(Vector2Int cell, bool clickedNow)
    {
        var chutePrefab = Selected.prefab != null ? Selected.prefab.GetComponent<FactoryChute>() : null;
        bool valid = chutePrefab != null ? chutePrefab.CanPlaceAt(cell, rotation) : FactoryGrid.Instance.IsFree(cell);
        ShowGhost(cell, rotation, valid, 1.5f);
        if (chutePrefab != null) ShowGhost(cell + rotation.Offset(), rotation, valid, 0.4f);
        Hint = HintFor(Selected, Selected.price, valid ? "" : "Something is in the way") + "   R: turn";

        if (!clickedNow) return;
        if (!valid) { Fail("Can't build that there: something is in the way."); return; }
        if (!Pay(Selected)) return;

        var building = Instantiate(Selected.prefab).GetComponent<GridBuilding>();
        building.Place(cell, rotation);
        Finish(building);
    }

    private void BuyExpansion(ShopItem item)
    {
        if (!FactoryGrid.Instance.HasLockedArea) { Toast("The factory is already as big as it gets."); return; }
        if (!Economy.Instance.TrySpend(item.price)) { Toast("Not enough money."); return; }
        FactoryGrid.Instance.UnlockNextArea();
        Shop.Instance.RegisterPurchase(item);
        Toast("The factory got bigger!");
    }

    // ---------- Moving ----------

    private void UpdateMove(Vector2Int cell, Mouse mouse, bool clickedNow)
    {
        bool drop = moveByDrag ? mouse.leftButton.wasReleasedThisFrame : clickedNow;
        bool valid;
        string problem = "";
        FactoryGrid grid = FactoryGrid.Instance;
        bool FreeFor(Vector2Int c) => grid.IsBuildable(c) && (grid.GetOccupant(c) == null || Moving.Owns(grid.GetOccupant(c)));

        if (Moving is ConveyorLine line)
        {
            Vector2Int offset = cell - moveGrabCell;
            valid = true;
            foreach (ConveyorTile t in line.Tiles)
            {
                bool ok = FreeFor(t.Cell + offset);
                valid &= ok;
                ShowGhost(t.Cell + offset, t.OutSide, ok, 0.3f);
            }
            if (!valid) problem = "Something is in the way";
            if (drop)
            {
                if (!valid) { Fail("Can't move the conveyor there: something is in the way."); return; }
                if (offset != Vector2Int.zero) line.MoveBy(offset);
                Cancel();
            }
        }
        else if (Moving is ConveyorMachine machine)
        {
            ConveyorTile tile = grid.Get<ConveyorTile>(cell);
            problem = BeltProblem(tile, machine);
            valid = problem == "";
            ShowGhost(cell, tile != null ? tile.OutSide : rotation, valid, 1.2f);
            if (drop)
            {
                if (!valid) { Fail(problem + "."); return; }
                if (tile != machine.Tile) machine.MoveTo(tile);
                Cancel();
            }
        }
        else if (Moving is AutoBoxer boxer)
        {
            FactoryChute chute = AutoBoxer.ChuteAt(cell);
            if (chute == null && boxer.Chute != null && cell == boxer.Cell) chute = boxer.Chute;
            valid = chute != null;
            problem = valid ? "" : "It has to go on a chute's bin";
            ShowGhost(cell, rotation, valid, 1.5f);
            if (drop)
            {
                if (!valid) { Fail(problem + "."); return; }
                boxer.MoveToChute(chute, rotation);
                Cancel();
            }
        }
        else if (Moving is FactoryChute chuteBuilding)
        {
            valid = chuteBuilding.CanMoveTo(cell, rotation);
            ShowGhost(cell, rotation, valid, 1.5f);
            ShowGhost(cell + rotation.Offset(), rotation, valid, 0.4f);
            problem = valid ? "" : "Something is in the way";
            if (drop)
            {
                if (!valid) { Fail("Can't move the chute there: something is in the way."); return; }
                chuteBuilding.MoveTo(cell, rotation);
                Cancel();
            }
        }
        else if (Moving is GridBuilding building)
        {
            valid = FreeFor(cell);
            ShowGhost(cell, rotation, valid, 1.5f);
            problem = valid ? "" : "Something is in the way";
            if (drop)
            {
                if (!valid) { Fail($"Can't move the {building.DisplayName} there: something is in the way."); return; }
                building.MoveTo(cell, rotation);
                ConveyorSystem.Instance.RebuildNetworksSoon();
                Cancel();
            }
        }
        else { Cancel(); return; }

        if (IsPlacing)
        {
            string how = moveByDrag ? "Release to put it here" : "Click to put it here";
            Hint = $"Moving {Moving.DisplayName}: {how}{(problem != "" ? $"  ({problem})" : "")}.   R: turn   Right click / Esc: cancel";
        }
    }

    // ---------- Helpers ----------

    private bool Pay(ShopItem item)
    {
        if (Economy.Instance.TrySpend(item.price)) return true;
        Fail($"Not enough money for the {item.displayName}.");
        return false;
    }

    private void Finish(FactoryComponent component)
    {
        component.PaidPrice = Selected.price;
        component.ShopId = Selected.id;
        Shop.Instance.RegisterPurchase(Selected);
        if (Selected.SoldOut) Cancel();
        else StopIfBroke();
    }

    // Can't afford another one: back to normal
    private void StopIfBroke()
    {
        if (Selected != null && !Economy.Instance.CanAfford(Selected.price)) Cancel();
    }

    private static string HintFor(ShopItem item, float cost, string problem)
    {
        string action = item.kind == PlaceKind.Conveyor ? "Click and drag to build" : "Click to build";
        string price = cost > 0f ? $"  €{cost:0.##}" : "";
        string issue = string.IsNullOrEmpty(problem) ? "" : $"  ({problem})";
        return $"{item.displayName}{price}: {action}{issue}.   Right click / Esc: stop building";
    }

    private static void Toast(string text)
    {
        if (FactoryUI.Instance != null) FactoryUI.Instance.Toast(text);
    }

    // See-through block on a cell, with a small marker on the side it faces
    private void ShowGhost(Vector2Int cell, Dir facing, bool valid, float height)
    {
        GameObject ghost;
        if (ghostsUsed < ghosts.Count) ghost = ghosts[ghostsUsed];
        else
        {
            ghost = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ghost.name = "Build Ghost";
            Destroy(ghost.GetComponent<Collider>());
            var arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arrow.name = "Facing";
            Destroy(arrow.GetComponent<Collider>());
            arrow.transform.SetParent(ghost.transform, false);
            arrow.transform.localPosition = new Vector3(0f, 0.5f, 0.42f);
            arrow.transform.localScale = new Vector3(0.3f, 0.2f, 0.16f);
            ghosts.Add(ghost);
        }
        ghostsUsed++;

        float size = FactoryGrid.Instance.CellSize * 0.96f;
        ghost.SetActive(true);
        ghost.transform.SetPositionAndRotation(FactoryGrid.Instance.CellCenter(cell) + Vector3.up * (height * 0.5f), facing.ToRotation());
        ghost.transform.localScale = new Vector3(size, height, size);
        Material m = valid ? ghostValid : ghostInvalid;
        foreach (Renderer r in ghost.GetComponentsInChildren<Renderer>()) r.sharedMaterial = m;
    }

    private void HideUnusedGhosts()
    {
        for (int i = ghostsUsed; i < ghosts.Count; i++) ghosts[i].SetActive(false);
    }

    private void HideGhosts()
    {
        foreach (GameObject g in ghosts) g.SetActive(false);
    }
}
