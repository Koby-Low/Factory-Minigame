using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerHands : MonoBehaviour
{
    public static GameObject HeldObject { get; private set; }
    public static string HoverHint { get; private set; } = "";

    [SerializeField] private Transform holdPoint;
    [Tooltip("How far from the player (metres, on the floor) things can be picked up or used.")]
    [SerializeField] private float reach = 7f;
    [SerializeField] private Camera cam;

    private PlayerController player;
    private GameObject held;
    private Vector2 pointer;
    private bool clickHeld;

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

    private bool Blocked() => Time.timeScale == 0f || BuildController.Instance.IsPlacing || GameUI.Instance.IsPointerOverUI(pointer);

    void Update()
    {
        if (held == null && HeldObject != null) HeldObject = null;
        if (Blocked()) { HoverHint = ""; return; }

        if (pressed != null && clickHeld && (pointer - pressPointer).magnitude > DragPixels)
        {
            if (pressedWasSelected && pressed.CanMove) BuildController.Instance.BeginMove(pressed, pressCell, true);
            pressed = null;
        }

        HoverHint = TryGetClicked(out RaycastHit hover) ? Describe(hover) : "";
    }

    void LateUpdate()
    {
        if (held != null) held.transform.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
    }


    private void Press()
    {
        FactoryComponent selected = MachineMenu.Instance.Target;
        if (!TryGetClicked(out RaycastHit hit)) { MachineMenu.Instance.Hide(); return; }
        Transform t = hit.collider.transform;

        if (held != null) ClickWhileHolding(hit, t);
        else ClickEmptyHanded(hit, t);

        pressedWasSelected = selected != null && pressed == selected;
        if (pressed != selected) MachineMenu.Instance.Hide();
    }

    private void ClickEmptyHanded(RaycastHit hit, Transform t)
    {
        BoxPile pile = t.GetComponentInParent<BoxPile>();
        Toy toy = t.GetComponentInParent<Toy>();
        Box box = t.GetComponentInParent<Box>();
        if (toy != null && toy.Locked) toy = null;
        if (box != null && box.Locked) box = null;

        if (pile == null && toy == null && box == null) { PressComponentAt(t, hit.point); return; }
        if (!InReach(hit.point)) { TooFar(); return; }

        if (pile != null)
        {
            Box newCup = pile.TakeBox(holdPoint.position);
            if (newCup != null) Hold(newCup.gameObject);
        }
        else if (toy != null) Hold(toy.gameObject);
        else if (!box.IsCatching)
        {
            ConveyorItem item = box.GetComponent<ConveyorItem>();
            if (item != null && item.OnBelt) item.Tile.RemoveItem(item, false);
            Hold(box.gameObject);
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
            MachineMenu.Instance.Show(c, pointer);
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

    private static ConveyorTile BeltAt(Transform t, Box box)
    {
        if (t.GetComponentInParent<ConveyorMachine>() != null) return null;
        ConveyorTile tile = t.GetComponentInParent<ConveyorTile>();
        if (tile == null && box != null && box.TryGetComponent(out ConveyorItem riding) && riding.OnBelt) tile = riding.Tile;
        return tile;
    }

    private static FactoryComponent SelectableAt(Transform t)
    {
        ConveyorMachine machine = t.GetComponentInParent<ConveyorMachine>();
        if (machine != null) return machine;
        ConveyorTile tile = t.GetComponentInParent<ConveyorTile>();
        if (tile != null) return tile.Machine != null ? tile.Machine : tile.Line;
        return t.GetComponentInParent<FactoryComponent>();
    }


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


    private bool InReach(Vector3 point)
    {
        Vector3 d = point - transform.position;
        d.y = 0f;
        return d.magnitude <= reach;
    }

    private void TooFar() => Message("Too far away: walk closer.");

    private static void Message(string text) => GameUI.Instance.Toast(text);
}
