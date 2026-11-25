using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Mouse interaction with the factory. Left click:
//  - empty hands: pick up a toy or a box, take a new box from the pile, pull a lever,
//    or select a machine / conveyor (opens it in the Upgrades tab)
//  - holding a toy: click an empty box to put the toy in it
//  - holding a box: click a conveyor to put it on the belt there
//  - holding anything: click the shredder to shred it, or click the floor to put it down
// Right click puts down what you're holding at your feet.
// Physical actions need the player close enough (Reach).
public class PlayerHands : MonoBehaviour
{
    public static GameObject HeldObject { get; private set; }
    // What a left click would do right now (shown at the bottom of the screen)
    public static string HoverHint { get; private set; } = "";

    [SerializeField] private Transform holdPoint;
    [Tooltip("How far from the player (metres, on the floor) things can be picked up or used.")]
    [SerializeField] private float reach = 7f;
    [Tooltip("How hard a carried toy is pulled to the hold point.")]
    [SerializeField] private float pullStrength = 15f;
    [SerializeField] private Camera cam;

    private GameObject held;
    private Rigidbody heldBody;   // toys: the body part being carried
    private bool holdingToy;
    private readonly List<Collider> disabledColliders = new List<Collider>();
    private Collider[] playerColliders;

    // A press on a machine / belt: a short click opens its menu, dragging moves it
    private FactoryComponent pressedComponent;
    private bool pressedWasSelected;
    private Vector2 pressScreen;
    private Vector2Int pressCell;
    private const float DragPixels = 12f;

    void Awake()
    {
        playerColliders = GetComponentsInChildren<Collider>();
        if (cam == null) cam = Camera.main;
    }

    void Update()
    {
        // Carried things can be destroyed by something else
        if (held == null && HeldObject != null) ClearHeld();
        if (held != null && held != HeldObject) ClearHeld();

        Mouse mouse = Mouse.current;
        if (mouse == null || cam == null) return;
        Vector2 screen = mouse.position.ReadValue();
        bool overUI = FactoryUI.Instance != null && FactoryUI.Instance.IsPointerOverUI(screen);
        bool placing = BuildController.Instance != null && BuildController.Instance.IsPlacing;
        if (overUI || placing) { HoverHint = ""; return; }

        // Pressed on a machine earlier: release = select it (blue, menu open); drag = move it, but only if it was
        // already selected before this press
        if (pressedComponent != null)
        {
            if (mouse.leftButton.isPressed && (screen - pressScreen).magnitude > DragPixels)
            {
                if (pressedWasSelected && pressedComponent.CanMove) BuildController.Instance.BeginMove(pressedComponent, pressCell, true);
                pressedComponent = null;
                return;
            }
            if (!mouse.leftButton.isPressed)
            {
                if (FactoryUI.Instance != null) FactoryUI.Instance.ShowMenu(pressedComponent, screen);
                pressedComponent = null;
            }
        }

        HoverHint = TryGetClicked(screen, out RaycastHit hover) ? Describe(hover) : "";
        if (mouse.leftButton.wasPressedThisFrame)
        {
            // Remember what was selected: pressing it again may start a move; anything else deselects it
            FactoryComponent selected = FactoryUI.Instance != null ? FactoryUI.Instance.MenuTarget : null;
            HandleClick(screen);
            pressedWasSelected = selected != null && pressedComponent == selected;
            if (!pressedWasSelected && FactoryUI.Instance != null && FactoryUI.Instance.MenuTarget == selected) FactoryUI.Instance.HideMenu();
        }
        if (mouse.rightButton.wasPressedThisFrame && held != null) DropAt(transform.position + transform.forward * 2f + Vector3.up * 1f);
    }

    void FixedUpdate()
    {
        if (!holdingToy || heldBody == null) return;
        Vector3 toTarget = holdPoint.position - heldBody.position;
        if (toTarget.magnitude > reach * 1.5f) { Release(); return; }   // got stuck
        heldBody.linearVelocity = toTarget * pullStrength;
        heldBody.angularVelocity *= 0.5f;
    }

    // ---------- Clicking ----------

    private void HandleClick(Vector2 screen)
    {
        if (!TryGetClicked(screen, out RaycastHit hit)) return;
        Transform t = hit.collider.transform;

        // Levers work with full or empty hands
        IClickable clickable = t.GetComponentInParent<IClickable>();
        if (clickable != null)
        {
            if (clickable.NeedsReach && !InReach(hit.point)) { TooFar(); return; }
            clickable.OnClicked();
            return;
        }

        if (held != null) ClickWhileHolding(hit, t);
        else ClickEmptyHanded(hit, t);
    }

    private void ClickEmptyHanded(RaycastHit hit, Transform t)
    {
        BoxPile pile = t.GetComponentInParent<BoxPile>();
        if (pile != null)
        {
            if (!InReach(hit.point)) { TooFar(); return; }
            Box box = pile.TakeBox(holdPoint.position);
            if (box != null) HoldBox(box);
            return;
        }

        Toy toy = t.GetComponentInParent<Toy>();
        if (toy != null)
        {
            if (!InReach(hit.point)) { TooFar(); return; }
            HoldToy(toy.gameObject, hit.rigidbody);
            return;
        }

        Box clickedBox = t.GetComponentInParent<Box>();
        if (clickedBox != null && clickedBox.Locked) { PressComponentAt(t, hit.point); return; }   // the boxer's cup: select the boxer
        if (clickedBox != null)
        {
            if (!InReach(hit.point)) { TooFar(); return; }
            if (clickedBox.IsCatching) return;
            ConveyorItem item = clickedBox.GetComponent<ConveyorItem>();
            if (item != null && item.OnBelt) item.Tile.RemoveItem(item, false);
            HoldBox(clickedBox);
            return;
        }

        PressComponentAt(t, hit.point);
    }

    private void ClickWhileHolding(RaycastHit hit, Transform t)
    {
        // Toy into an empty box
        Box box = t.GetComponentInParent<Box>();
        if (holdingToy && box != null && box.gameObject != held)
        {
            if (!InReach(hit.point)) { TooFar(); return; }
            if (box.IsFilled || box.IsCatching) { Message("That box is already full."); return; }
            if (box.FlapsClosed) { Message("That box is closed."); return; }
            GameObject toy = held;
            Release();
            box.TryPutToyIn(toy);
            return;
        }

        // Shred it
        ShredderMachine shredder = t.GetComponentInParent<ShredderMachine>();
        if (shredder != null)
        {
            if (!InReach(hit.point)) { TooFar(); return; }
            GameObject obj = held;
            Release();
            if (!shredder.Feed(obj)) Message("The shredder is busy.");
            return;
        }

        // Put an empty box back on the pile
        if (!holdingToy && t.GetComponentInParent<BoxPile>() != null)
        {
            Box carried = held.GetComponent<Box>();
            if (carried != null && !carried.IsFilled)
            {
                if (!InReach(hit.point)) { TooFar(); return; }
                GameObject obj = held;
                Release();
                Destroy(obj);
                return;
            }
        }

        // Box onto a conveyor (on a plain belt tile, or where another box is riding)
        if (!holdingToy)
        {
            ConveyorTile tile = t.GetComponentInParent<ConveyorTile>();
            if (tile == null && box != null && box.TryGetComponent(out ConveyorItem riding) && riding.OnBelt) tile = riding.Tile;
            if (tile != null && t.GetComponentInParent<ConveyorMachine>() == null)
            {
                if (!InReach(hit.point)) { TooFar(); return; }
                if (tile.Machine != null) { Message("Put boxes on a plain belt, not on a machine."); return; }
                PutOnBelt(tile, hit.point);
                return;
            }
        }

        // Clicked a machine: show its menu, keep holding
        if (t.GetComponentInParent<FactoryComponent>() != null && t.GetComponentInParent<ConveyorTile>() == null)
        {
            FactoryComponent c = SelectableAt(t);
            if (c != null && FactoryUI.Instance != null) FactoryUI.Instance.ShowMenu(c, Mouse.current.position.ReadValue());
            return;
        }

        // Anywhere else: put it down there
        if (!InReach(hit.point)) { TooFar(); return; }
        DropAt(hit.point + Vector3.up * 0.6f);
    }

    private void PressComponentAt(Transform t, Vector3 point)
    {
        FactoryComponent component = SelectableAt(t);
        if (component == null) return;
        pressedComponent = component;
        pressScreen = Mouse.current.position.ReadValue();
        pressCell = FactoryGrid.Instance.WorldToCell(point);
    }

    private bool TryGetClicked(Vector2 screen, out RaycastHit result)
    {
        Ray ray = cam.ScreenPointToRay(screen);
        RaycastHit[] hits = Physics.RaycastAll(ray, 500f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;                       // the player
            if (held != null && hit.collider.transform.IsChildOf(held.transform)) continue;   // what you carry
            result = hit;
            return true;
        }
        result = default;
        return false;
    }

    // The same choices as HandleClick, as a sentence for the hint at the bottom of the screen
    private string Describe(RaycastHit hit)
    {
        Transform t = hit.collider.transform;
        string far = InReach(hit.point) ? "" : "  (too far - walk closer)";
        string drop = held != null ? "     Right click: put it down at your feet" : "";

        ConveyorLever lever = t.GetComponentInParent<ConveyorLever>();
        if (lever != null) return (lever.Line != null && lever.Line.Running ? "Click: stop this conveyor line" : "Click: start this conveyor line") + far + drop;

        if (held == null)
        {
            if (t.GetComponentInParent<BoxPile>() != null) return "Click: take an empty teacup" + far;
            Toy toy = t.GetComponentInParent<Toy>();
            if (toy != null) return $"Click: pick up the {(toy.Definition != null ? toy.Definition.toyName : "toy")}" + far;
            Box box = t.GetComponentInParent<Box>();
            if (box != null && !box.Locked) return (box.IsFilled ? "Click: pick up the teacup" : "Click: pick up the empty teacup") + far;
            FactoryComponent c = SelectableAt(t);
            return c != null ? $"Click: menu for {c.DisplayName}   Drag: move it" : "";
        }

        Box target = t.GetComponentInParent<Box>();
        if (holdingToy && target != null && target.gameObject != held)
            return (target.IsFilled || target.IsCatching ? "That box is already full" : target.FlapsClosed ? "That box is closed" : "Click: put the toy in this box") + far + drop;
        if (t.GetComponentInParent<ShredderMachine>() != null) return "Click: shred it" + far + drop;
        if (!holdingToy && t.GetComponentInParent<BoxPile>() != null && held.GetComponent<Box>() is Box b && !b.IsFilled)
            return "Click: put the box back on the pile" + far + drop;
        if (!holdingToy)
        {
            ConveyorTile tile = t.GetComponentInParent<ConveyorTile>();
            if (tile == null && target != null && target.TryGetComponent(out ConveyorItem riding) && riding.OnBelt) tile = riding.Tile;
            if (tile != null && t.GetComponentInParent<ConveyorMachine>() == null)
                return (tile.Machine != null ? "Boxes go on a plain belt, not on a machine" : "Click: put the box on the belt") + far + drop;
        }
        if (t.GetComponentInParent<FactoryComponent>() != null && t.GetComponentInParent<ConveyorTile>() == null)
            return $"Click: menu for {SelectableAt(t)?.DisplayName}" + drop;
        return (holdingToy ? "Click: drop the toy here" : "Click: put the box down here") + far + drop;
    }

    private static FactoryComponent SelectableAt(Transform t)
    {
        ConveyorMachine machine = t.GetComponentInParent<ConveyorMachine>();
        ConveyorTile tile = t.GetComponentInParent<ConveyorTile>();
        FactoryComponent c = machine != null ? machine
             : tile != null ? (tile.Machine != null ? tile.Machine : (FactoryComponent)tile.Line)
             : t.GetComponentInParent<FactoryComponent>();
        return c;
    }

    // ---------- Holding ----------

    private void HoldToy(GameObject toy, Rigidbody part)
    {
        held = toy;
        HeldObject = toy;
        holdingToy = true;
        Toy toyInfo = toy.GetComponent<Toy>();
        Rigidbody body = toyInfo != null ? toyInfo.MainBody : null;
        heldBody = body != null ? body : part != null ? part : toy.GetComponentInChildren<Rigidbody>();
        SetCollisionWithPlayer(toy, false);
    }

    private void HoldBox(Box box)
    {
        held = box.gameObject;
        HeldObject = held;
        holdingToy = false;

        foreach (Rigidbody rb in held.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
        disabledColliders.Clear();
        foreach (Collider c in held.GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger || !c.enabled) continue;
            c.enabled = false;
            disabledColliders.Add(c);
        }
        held.transform.SetParent(holdPoint, true);   // keep its world size (the player is scaled)
        held.transform.localPosition = Vector3.zero;
        held.transform.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
    }

    void LateUpdate()
    {
        if (held != null && !holdingToy)
            held.transform.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
    }

    private void PutOnBelt(ConveyorTile tile, Vector3 point)
    {
        Box box = held.GetComponent<Box>();
        if (box == null) return;
        GameObject obj = held;
        Release();
        foreach (Rigidbody rb in obj.GetComponentsInChildren<Rigidbody>())
            if (rb.gameObject != obj && rb.GetComponent<Joint>() != null) rb.isKinematic = false;   // open flaps swing again

        ConveyorItem item = ConveyorItem.For(obj);
        if (!tile.TryInsert(item, tile.InSide, tile.ProgressNear(point)))
        {
            Message("No room on the belt there.");
            HoldBox(box);
        }
    }

    private void DropAt(Vector3 position)
    {
        if (held == null) return;
        GameObject obj = held;
        bool wasToy = holdingToy;
        Release();

        if (wasToy) return;   // a toy just falls from where it's carried

        obj.transform.position = position;
        foreach (Rigidbody rb in obj.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = false;
    }

    // Lets go (doesn't move it)
    private void Release()
    {
        if (held == null) { ClearHeld(); return; }

        if (holdingToy)
        {
            SetCollisionWithPlayer(held, true);
        }
        else
        {
            held.transform.SetParent(null, true);
            foreach (Collider c in disabledColliders) if (c != null) c.enabled = true;
            disabledColliders.Clear();
        }
        ClearHeld();
    }

    private void ClearHeld()
    {
        held = null;
        HeldObject = null;
        heldBody = null;
        holdingToy = false;
        disabledColliders.Clear();
    }

    private void SetCollisionWithPlayer(GameObject obj, bool collide)
    {
        foreach (Collider c in obj.GetComponentsInChildren<Collider>())
            foreach (Collider p in playerColliders)
                if (p != null && c != null) Physics.IgnoreCollision(c, p, !collide);
    }

    // ---------- Helpers ----------

    private bool InReach(Vector3 point)
    {
        Vector3 d = point - transform.position;
        d.y = 0f;
        return d.magnitude <= reach;
    }

    private void TooFar() => Message("Too far away - walk closer.");

    private static void Message(string text)
    {
        if (FactoryUI.Instance != null) FactoryUI.Instance.Toast(text);
    }
}
