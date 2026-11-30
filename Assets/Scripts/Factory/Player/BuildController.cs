using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Building and moving things in the factory.
//
// Building: select an item in the store (only if you can afford it), then click in the factory to buy and place it.
//  - Conveyor: click and drag from the start to the end cell (one bend at most). Each tile costs the tile price,
//    bends cost a bit more. Start on the last piece of a line (or end on the first piece) to join onto it; over the
//    middle of a line nothing is built.
//  - Machines that go on a belt (splitter, merger, scanner, sorter): click a straight conveyor tile.
//  - Automatic boxer: click a chute's bin.
//  - Other buildings: click a free cell.
// After placing (or when it can't go there, or you can't pay) building stops: select it in the store again for another.
// Placing plays the player's Build animation.
//
// Moving: click something to select it (it turns blue), then drag it (or choose Move in its menu). The thing itself
// follows the mouse (blue where it can go, red where it can't) and is dropped where you let go. A belt moves together
// with every belt connected to it. R (Turn) turns it, right click (Cancel) puts it back.
// Point, Click, Cancel and Turn are called by the Player Input component.
public class BuildController : MonoBehaviour
{
    public static BuildController Instance { get; private set; }

    [SerializeField] private Camera cam;
    [SerializeField] private PlayerController player;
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
    // While moving, the real object follows the mouse: where everything was, to put it back
    private readonly List<(Transform t, Vector3 position, Quaternion rotation)> moveOriginals = new List<(Transform, Vector3, Quaternion)>();
    private Color? moveTint;
    private readonly List<GameObject> ghosts = new List<GameObject>();
    private int ghostsUsed;

    // Input this frame (set by the Player Input events, cleared at the end of the frame)
    private Vector2 pointer;
    private bool clickPressed, clickReleased;

    void Awake()
    {
        Instance = this;
        if (cam == null) cam = Camera.main;
    }

    // ---------- Input (Player Input component events) ----------

    public void Point(InputAction.CallbackContext context) => pointer = context.ReadValue<Vector2>();

    public void Click(InputAction.CallbackContext context)
    {
        if (context.started) clickPressed = true;
        if (context.canceled) clickReleased = true;
    }

    public void CancelPlacing(InputAction.CallbackContext context)
    {
        if (context.performed && IsPlacing) Cancel();
    }

    public void Turn(InputAction.CallbackContext context)
    {
        if (context.performed && IsPlacing) rotation = rotation.Clockwise();
    }

    void LateUpdate()
    {
        clickPressed = false;
        clickReleased = false;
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
        MachineMenu.Instance.Hide();
        Cancel();
        Moving = component;
        moveByDrag = byDrag;
        moveGrabCell = grabCell;
        if (component is GridBuilding b) rotation = b.Facing;
        ignoreClicksUntilFrame = Time.frameCount + 1;

        moveOriginals.Clear();
        foreach (Transform part in component.MoveParts()) moveOriginals.Add((part, part.position, part.rotation));
        moveTint = null;
    }

    public void Cancel()
    {
        RestoreMovePreview();
        Selected = null;
        Moving = null;
        dragging = false;
        Hint = "";
        HideGhosts();
    }

    // Puts a moved-but-not-dropped object back where it was
    private void RestoreMovePreview()
    {
        foreach (var (part, position, rotation) in moveOriginals)
            if (part != null) part.SetPositionAndRotation(position, rotation);
        SetMoveTint(null);
        moveOriginals.Clear();
    }

    // While moving: blue where it can go, red where it can't
    private void SetMoveTint(Color? colour)
    {
        if (colour == moveTint) return;
        moveTint = colour;
        var parts = new List<Transform>();
        foreach (var (part, _, _) in moveOriginals) parts.Add(part);
        Highlight.Set(parts, colour);
    }

    // Drops the moved object: first back to where it was, then really moved (which places it properly)
    private void CommitMove(System.Action move)
    {
        foreach (var (part, position, rotation) in moveOriginals)
            if (part != null) part.SetPositionAndRotation(position, rotation);
        SetMoveTint(null);
        moveOriginals.Clear();
        move();
        Moving = null;
        Cancel();
    }

    // Shows the object at a cell while it's being moved
    private void Preview(Transform part, Vector2Int cell, Dir facing)
    {
        part.SetPositionAndRotation(FactoryGrid.Instance.CellCenter(cell), facing.ToRotation());
    }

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

        if (Time.timeScale == 0f) return;   // paused
        bool overUI = GameUI.Instance.IsPointerOverUI(pointer);
        if (overUI && !dragging && !moveByDrag) { HideGhosts(); return; }
        if (!FactoryGrid.Instance.ScreenToCell(cam, pointer, out Vector2Int cell, out _)) { HideGhosts(); return; }

        bool clickedNow = clickPressed && Time.frameCount > ignoreClicksUntilFrame;

        if (Moving != null) UpdateMove(cell, clickedNow);
        else
        {
            switch (Selected.kind)
            {
                case PlaceKind.Conveyor: UpdateConveyor(cell, clickedNow); break;
                case PlaceKind.OnConveyor: UpdateOnConveyor(cell, clickedNow); break;
                case PlaceKind.AtChute: UpdateAtChute(cell, clickedNow); break;
                default: UpdateBuilding(cell, clickedNow); break;
            }
        }
        HideUnusedGhosts();
    }

    // ---------- Conveyors ----------

    private void UpdateConveyor(Vector2Int cell, bool clickedNow)
    {
        if (clickedNow) { dragging = true; dragStart = cell; }

        List<TileSpec> path = ConveyorSystem.PlanPath(dragging ? dragStart : cell, cell, rotation);
        ConveyorSystem.LinePlan plan = ConveyorSystem.PlanDrag(path);
        float cost = ConveyorLine.PriceOf(plan.NewTiles, Selected);
        bool affordable = Economy.Instance.CanAfford(cost);

        foreach (TileSpec s in plan.NewTiles) ShowGhost(s.cell, s.outSide, plan.Valid && affordable, 0.3f);
        if (plan.StartJoin != null) ShowGhost(plan.StartJoin.Cell, plan.StartJoinOut, plan.Valid && affordable, 0.4f);
        if (plan.EndJoin != null) ShowGhost(plan.EndJoin.Cell, plan.EndJoin.OutSide, plan.Valid && affordable, 0.4f);
        if (!plan.Valid && plan.NewTiles.Count == 0) ShowGhost(cell, rotation, false, 0.3f);
        string joins = plan.StartJoin != null || plan.EndJoin != null ? "  (joins the existing belt)" : "";
        Hint = HintFor(Selected, cost, plan.Valid ? (affordable ? "" : "Not enough money") : plan.Problem) + joins;

        if (dragging && clickReleased)
        {
            dragging = false;
            if (!plan.Valid) { Fail("Can't build that conveyor: " + plan.Problem.ToLower() + "."); return; }
            if (!Economy.Instance.TrySpend(cost)) { Fail("Not enough money for that conveyor."); return; }
            ConveyorLine line = ConveyorSystem.Instance.BuildPlan(plan);
            line.PaidPrice = cost;
            line.ShopId = Selected.id;
            Shop.Instance.RegisterPurchase(Selected);
            player.PlayBuild();
            Cancel();   // placed: back to normal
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

    private void UpdateMove(Vector2Int cell, bool clickedNow)
    {
        bool drop = moveByDrag ? clickReleased : clickedNow;
        bool valid;
        string problem = "";
        FactoryGrid grid = FactoryGrid.Instance;
        bool FreeFor(Vector2Int c) => grid.IsBuildable(c) && (grid.GetOccupant(c) == null || Moving.Owns(grid.GetOccupant(c)));

        if (Moving is ConveyorLine line)
        {
            // The belt and every belt connected to it move together, so they stay connected
            List<ConveyorLine> group = line.Connected();
            Vector2Int offset = cell - moveGrabCell;
            Vector3 shift = new Vector3(offset.x, 0f, offset.y) * grid.CellSize;
            valid = true;
            foreach (ConveyorLine l in group)
                foreach (ConveyorTile t in l.Tiles)
                {
                    Vector2Int c = t.Cell + offset;
                    Component occupant = grid.GetOccupant(c);
                    valid &= grid.IsBuildable(c) && (occupant == null || (occupant is ConveyorTile ot && group.Contains(ot.Line)));
                }
            foreach (var (part, position, _) in moveOriginals)
                if (part != null) part.position = position + shift;
            if (!valid) problem = "Something is in the way";
            if (drop)
            {
                if (!valid) { Fail("Can't move the conveyor there: something is in the way."); return; }
                CommitMove(() => { if (offset != Vector2Int.zero) foreach (ConveyorLine l in group) l.MoveBy(offset); });
                return;
            }
        }
        else if (Moving is ConveyorMachine machine)
        {
            ConveyorTile tile = grid.Get<ConveyorTile>(cell);
            problem = BeltProblem(tile, machine);
            valid = problem == "";
            Preview(machine.transform, cell, tile != null ? tile.OutSide : machine.Tile.OutSide);
            if (drop)
            {
                if (!valid) { Fail(problem + "."); return; }
                CommitMove(() => { if (tile != machine.Tile) machine.MoveTo(tile); });
                return;
            }
        }
        else if (Moving is AutoBoxer boxer)
        {
            // Onto another chute's bin (or its own place, turned)
            FactoryChute chute = AutoBoxer.ChuteAt(cell);
            if (chute == null && boxer.Chute != null && cell == boxer.Cell) chute = boxer.Chute;
            valid = chute != null;
            problem = valid ? "" : "It has to go on a toy chute's bin";
            Preview(boxer.transform, cell, rotation);
            if (drop)
            {
                if (!valid) { Fail(problem + "."); return; }
                Dir facing = rotation;
                CommitMove(() => boxer.MoveToChute(chute, facing));
                return;
            }
        }
        else if (Moving is FactoryChute chuteBuilding)
        {
            valid = chuteBuilding.CanMoveTo(cell, rotation);
            Preview(chuteBuilding.transform, cell, rotation);
            if (chuteBuilding.Boxer != null) Preview(chuteBuilding.Boxer.transform, cell + rotation.Offset(), chuteBuilding.Boxer.Facing);
            problem = valid ? "" : "Something is in the way";
            if (drop)
            {
                if (!valid) { Fail("Can't move the chute there: something is in the way."); return; }
                Dir facing = rotation;
                CommitMove(() => chuteBuilding.MoveTo(cell, facing));
                return;
            }
        }
        else if (Moving is GridBuilding building)
        {
            valid = FreeFor(cell);
            Preview(building.transform, cell, rotation);
            problem = valid ? "" : "Something is in the way";
            if (drop)
            {
                if (!valid) { Fail($"Can't move the {building.DisplayName} there: something is in the way."); return; }
                Dir facing = rotation;
                CommitMove(() => building.MoveTo(cell, facing));
                return;
            }
        }
        else { Cancel(); return; }

        SetMoveTint(valid ? Highlight.Selected : Highlight.Invalid);
        string how = moveByDrag ? "Release to put it here" : "Click to put it here";
        string what = Moving is ConveyorLine cl && cl.Connected().Count > 1 ? $"{cl.Connected().Count} connected belts" : Moving.DisplayName;
        Hint = $"Moving {what}: {how}{(problem != "" ? $"  ({problem})" : "")}.   R: turn   Right click: put it back";
    }

    // Turns a building a quarter turn where it stands (a chute needs room for its bin on the new side)
    public bool TryRotate(GridBuilding building, bool clockwise = true)
    {
        if (building == null || !building.CanMove) return false;
        Dir facing = clockwise ? building.Facing.Clockwise() : building.Facing.CounterClockwise();
        if (building is FactoryChute chute && !chute.CanMoveTo(chute.Cell, facing)) { Toast("No room to turn it: the bin needs the next cell free."); return false; }
        building.MoveTo(building.Cell, facing);
        return true;
    }

    // ---------- Helpers ----------

    private bool Pay(ShopItem item)
    {
        if (Economy.Instance.TrySpend(item.price)) return true;
        Fail($"Not enough money for the {item.displayName}.");
        return false;
    }

    // Placed: pay, count it, and go back to normal
    private void Finish(FactoryComponent component)
    {
        component.PaidPrice = Selected.price;
        component.ShopId = Selected.id;
        Shop.Instance.RegisterPurchase(Selected);
        player.PlayBuild();
        Cancel();
    }

    private static string HintFor(ShopItem item, float cost, string problem)
    {
        string action = item.kind == PlaceKind.Conveyor ? "Click and drag to build" : "Click to build";
        string price = cost > 0f ? $"  €{cost:0.##}" : "";
        string issue = string.IsNullOrEmpty(problem) ? "" : $"  ({problem})";
        return $"{item.displayName}{price}: {action}{issue}.   Right click: stop building";
    }

    private static void Toast(string text)
    {
        GameUI.Instance.Toast(text);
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
