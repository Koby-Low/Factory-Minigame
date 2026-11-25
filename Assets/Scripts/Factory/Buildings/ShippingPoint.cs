using UnityEngine;

// Boxes delivered here by a conveyor (from any side) are sold.
public class ShippingPoint : GridBuilding, IItemReceiver
{
    public override string GroupName => "Shipping points";
    public int BoxesSold { get; private set; }
    public float Earned { get; private set; }

    public override string Status => $"Boxes sold: {BoxesSold}\nEarned here: €{Earned:0.##}";

    public bool CanReceive(ConveyorItem item, Dir fromSide) => true;

    public void Receive(ConveyorItem item)
    {
        Box box = item.Box;
        float money = Economy.Instance != null ? Economy.Instance.Sell(box) : 0f;
        BoxesSold++;
        Earned += money;

        bool empty = box == null || box.ContentsToy == null;
        string text = empty ? "EMPTY BOX! Customers are angry" : (money >= 0f ? $"+€{money:0.##}" : $"-€{-money:0.##}");
        Color colour = empty || money < 0f ? new Color(1f, 0.3f, 0.25f) : money > 0f ? new Color(0.3f, 1f, 0.4f) : Color.white;
        FloatingText.Spawn(text, transform.position + Vector3.up * 2.5f, colour);

        Destroy(item.gameObject);
    }
}
