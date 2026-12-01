using UnityEngine;
using UnityEngine.InputSystem;

// What the player does with the mouse in the factory. Left click (the Click action):
//  - empty hands: pick up a toy or a teacup, take a new teacup from the pile, or select a machine or belt
//    (a short click opens its menu; dragging a machine that is already selected moves it)
//  - holding a toy: click an empty teacup to put the toy in it
//  - holding a teacup: click a belt to put it on there, or the pile to put it back
//  - holding anything: click the shredder to shred it, or the floor to put it down there
// Right click (the Drop action) puts down what you're holding at your feet.
// Picking up and putting down needs the player close enough (reach) and plays the Grab animation.
// Point, Click and Drop are called by the Player Input component.
public class PlayerHands : MonoBehaviour
{
    public static GameObject HeldObject { get; private set; }
    // What a left click would do right now (shown at the bottom of the screen)
    public static string HoverHint { get; private set; } = "";

    [SerializeField] private Transform holdPoint;
    [Tooltip("How far from the player (metres, on the floor) things can be picked up or used.")]
    [SerializeField] private float reach = 7f;
    [SerializeField] private Camera cam;

    private PlayerController player;
    private GameObject held;
    private Vector2 pointer;
    private bool clickHeld;

    // A press on a machine or belt: letting go opens its menu, dragging an already selected one moves it
    private FactoryComponent pressed;
    private bool pressedWasSelected;
    private Vector2 pressPointer;
    private Vector2Int pressCell;
    private const float DragPixels = 12f;

    void Awake()
    {
        player = GetComponent<PlayerController>();
        if (cam == null) cam = Camera.main;
    }

    // ---------- Input (Player Input component events) ----------

    public void Point(InputAction.CallbackContext context)
    {
        pointer = context.ReadValue<Vector2>();
    }

    public void Click(InputAction.CallbackContext context)
    {
        if (context.started)
        {
            clickHeld = true;
            if (!Blocked()) Press();
        }
        else if (context.canceled)
        {
            clickHeld = false;
            if (pressed != null) { MachineMenu.Instance.Show(pressed, pointer); pressed = null; }
        }
    }

    public void Drop(InputAction.CallbackContext context)
    {
        if (context.performed && held != null && !Blocked()) DropAt(transform.position + transform.forward * 2f + Vector3.up);
    }

    // Building, paused, or the mouse is on the UI: the clicks aren't for the world
    private bool Blocked() => Time.timeScale == 0f || BuildController.Instance.IsPlacing || GameUI.Instance.IsPointerOverUI(pointer);

    void Update()
    {
        if (held == null && HeldObject != null) HeldObject = null;   // what we carried was destroyed
        if (Blocked()) { HoverHint = ""; return; }

        // Pressed on an already selected machine and dragged: move it
        if (pressed != null && clickHeld && (pointer - pressPointer).magnitude > DragPixels)
        {
            if (pressedWasSelected && pressed.CanMove) BuildController.Instance.BeginMove(pressed, pressCell, true);
            pressed = null;
        }

        HoverHint = TryGetClicked(out RaycastHit hover) ? Describe(hover) : "";
    }

    void LateUpdate()
    {
        if (held != null) held.transform.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);   // carried upright
    }

    // ---------- Clicking ----------

    private void Press()
    {
        FactoryComponent selected = MachineMenu.Instance.Target;
        if (!TryGetClicked(out RaycastHit hit)) { MachineMenu.Instance.Hide(); return; }
        Transform t = hit.collider.transform;

        if (held != null) ClickWhileHolding(hit, t);
        else ClickEmptyHanded(hit, t);

        // Pressing the selected machine again may start a move; pressing anything else deselects it
        pressedWasSelected = selected != null && pressed == selected;
        if (pressed != selected) MachineMenu.Instance.Hide();
    }

    private void ClickEmptyHanded(RaycastHit hit, Transform t)
    {
        BoxPile pile = t.GetComponentInParent<BoxPile>();
        Toy toy = t.GetComponentInParent<Toy>();
        Box box = t.GetComponentInParent<Box>();

        if (pile != null)
        {
            if (!InReach(hit.point)) { TooFar(); return; }
            Box newCup = pile.TakeBox(holdPoint.position);
            if (newCup != null) Hold(newCup.gameObject);
        }
        else if (toy != null && !toy.Locked)
        {
            if (!InReach(hit.point)) { TooFar(); return; }
            Hold(toy.gameObject);
        }
        else if (box != null && !box.Locked)
        {
            if (!InReach(hit.point)) { TooFar(); return; }
            if (box.IsCatching) return;
            ConveyorItem item = box.GetComponent<ConveyorItem>();
            if (item != null && item.OnBelt) item.Tile.RemoveItem(item, false);
            Hold(box.gameObject);
        }
        else
        {
            PressComponentAt(t, hit.point);   // a machine, a belt (or the boxer's locked cup: selects the boxer)
        }
    }

    private void ClickWhileHolding(RaycastHit hit, Transform t)
    {
        bool holdingToy = held.GetComponent<Toy>() != null;
        Box box = t.GetComponentInParent<Box>();
        ShredderMachine shredder = t.GetComponentInParent<ShredderMachine>();
        ConveyorTile tile = BeltAt(t, box);

        if (holdingToy && box != null)
        {
            // The toy into an empty teacup
            if (!InReach(hit.point)) { TooFar(); return; }
            if (box.IsFilled || box.IsCatching) { Message("That teacup is already full."); return; }
            GameObject toy = LetGo();
            box.TryPutToyIn(toy);
        }
        else if (shredder != null)
        {
            if (!InReach(hit.point)) { TooFar(); return; }
            GameObject obj = LetGo();
            if (!shredder.Feed(obj)) { Message("The shredder is busy."); Hold(obj); }
        }
        else if (!holdingToy && t.GetComponentInParent<BoxPile>() != null && !held.GetComponent<Box>().IsFilled)
        {
            // An empty teacup back on the pile
            if (!InReach(hit.point)) { TooFar(); return; }
            Destroy(LetGo());
        }
        else if (!holdingToy && tile != null)
        {
            if (!InReach(hit.point)) { TooFar(); return; }
            if (tile.Machine != null) { Message("Put teacups on a plain belt, not on a machine."); return; }
            PutOnBelt(tile, hit.point);
        }
        else if (SelectableAt(t) is FactoryComponent c && !(c is ConveyorLine))
        {
            MachineMenu.Instance.Show(c, pointer);   // a machine's menu, still holding
        }
        else
        {
            if (!InReach(hit.point)) { TooFar(); return; }
            DropAt(hit.point + Vector3.up * 0.6f);
        }
    }

    private void PressComponentAt(Transform t, Vector3 point)
    {
        pressed = SelectableAt(t);
        pressPointer = pointer;
        pressCell = FactoryGrid.Instance.WorldToCell(point);
    }

    // The first thing under the mouse that isn't the player or what they carry
    private bool TryGetClicked(out RaycastHit result)
    {
        RaycastHit[] hits = Physics.RaycastAll(cam.ScreenPointToRay(pointer), 500f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (held != null && hit.collider.transform.IsChildOf(held.transform)) continue;
            result = hit;
            return true;
        }
        result = default;
        return false;
    }

    // The same choices as the clicks above, as a sentence for the hint at the bottom of the screen
    private string Describe(RaycastHit hit)
    {
        Transform t = hit.collider.transform;
        string far = InReach(hit.point) ? "" : "  (too far: walk closer)";
        Box box = t.GetComponentInParent<Box>();

        if (held == null)
        {
            if (t.GetComponentInParent<BoxPile>() != null) return "Click: take an empty teacup" + far;
            if (t.GetComponentInParent<Toy>() is Toy hoverToy && !hoverToy.Locked) return "Click: pick up the top hat" + far;
            if (box != null && !box.Locked) return "Click: pick up the teacup" + far;
            FactoryComponent c = SelectableAt(t);
            return c != null ? $"Click: menu for {c.DisplayName}" : "";
        }

        string drop = "     Right click: put it down";
        bool holdingToy = held.GetComponent<Toy>() != null;
        if (holdingToy && box != null) return (box.IsFilled ? "That teacup is already full" : "Click: put the hat in this teacup") + far + drop;
        if (t.GetComponentInParent<ShredderMachine>() != null) return "Click: shred it" + far + drop;
        if (!holdingToy && t.GetComponentInParent<BoxPile>() != null) return "Click: put the teacup back" + far + drop;
        ConveyorTile tile = BeltAt(t, box);
        if (!holdingToy && tile != null) return (tile.Machine != null ? "Teacups go on a plain belt, not on a machine" : "Click: put the teacup on the belt") + far + drop;
        return (holdingToy ? "Click: drop the hat here" : "Click: put the teacup down here") + far + drop;
    }

    // The belt clicked (directly, or through a cup riding on it), unless a machine is in the way
    private static ConveyorTile BeltAt(Transform t, Box box)
    {
        if (t.GetComponentInParent<ConveyorMachine>() != null) return null;
        ConveyorTile tile = t.GetComponentInParent<ConveyorTile>();
        if (tile == null && box != null && box.TryGetComponent(out ConveyorItem riding) && riding.OnBelt) tile = riding.Tile;
        return tile;
    }

    // What a click on this selects: a machine, a belt's machine or line, or a building
    private static FactoryComponent SelectableAt(Transform t)
    {
        ConveyorMachine machine = t.GetComponentInParent<ConveyorMachine>();
        if (machine != null) return machine;
        ConveyorTile tile = t.GetComponentInParent<ConveyorTile>();
        if (tile != null) return tile.Machine != null ? tile.Machine : tile.Line;
        return t.GetComponentInParent<FactoryComponent>();
    }

    // ---------- Holding ----------

    // Carried in front of the player: no physics while held
    private void Hold(GameObject obj)
    {
        if (obj.TryGetComponent(out SpoutLaunch launch)) launch.CancelAndRestoreScale();
        held = obj;
        HeldObject = obj;
        foreach (Rigidbody rb in obj.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
        foreach (Collider c in obj.GetComponentsInChildren<Collider>()) c.enabled = false;
        obj.transform.SetParent(holdPoint, true);
        obj.transform.localPosition = Vector3.zero;
        player.PlayGrab();
    }

    // Lets go of what's carried (it stays where it is, with physics again) and returns it
    private GameObject LetGo()
    {
        GameObject obj = held;
        held = null;
        HeldObject = null;
        obj.transform.SetParent(null, true);
        foreach (Collider c in obj.GetComponentsInChildren<Collider>()) c.enabled = true;
        foreach (Rigidbody rb in obj.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = false;
        player.PlayGrab();
        return obj;
    }

    private void DropAt(Vector3 position)
    {
        GameObject obj = LetGo();
        obj.transform.position = position;
    }

    private void PutOnBelt(ConveyorTile tile, Vector3 point)
    {
        GameObject obj = LetGo();
        ConveyorItem item = ConveyorItem.For(obj);
        if (tile.TryInsert(item, tile.InSide, tile.ProgressNear(point))) return;
        Message("No room on the belt there.");
        Hold(obj);
    }

    // ---------- Helpers ----------

    private bool InReach(Vector3 point)
    {
        Vector3 d = point - transform.position;
        d.y = 0f;
        return d.magnitude <= reach;
    }

    private void TooFar() => Message("Too far away: walk closer.");

    private static void Message(string text) => GameUI.Instance.Toast(text);
}
