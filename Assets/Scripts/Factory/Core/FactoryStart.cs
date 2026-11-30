using UnityEngine;

// Builds what the factory starts with: a chute with a bin, one conveyor line to a shipping point, and a shredder.
// (The box pile is placed in the scene; its cell is reserved here so nothing gets built on it.)
public class FactoryStart : MonoBehaviour
{
    [Header("Chute")]
    [SerializeField] private FactoryChute chutePrefab;
    [SerializeField] private Vector2Int chuteCell = new Vector2Int(2, 11);
    [SerializeField] private Dir chuteFacing = Dir.South;

    [Header("Conveyor to the shipping point")]
    [SerializeField] private Vector2Int conveyorFrom = new Vector2Int(4, 8);
    [SerializeField] private Vector2Int conveyorTo = new Vector2Int(12, 8);
    [SerializeField] private ShippingPoint shippingPrefab;

    [Header("Shredder")]
    [SerializeField] private ShredderMachine shredderPrefab;
    [SerializeField] private Vector2Int shredderCell = new Vector2Int(2, 7);

    [Header("Box pile")]
    [SerializeField] private BoxPile boxPile;

    void Start()
    {
        FactoryGrid grid = FactoryGrid.Instance;

        if (boxPile != null) grid.Occupy(grid.WorldToCell(boxPile.transform.position), boxPile);

        if (chutePrefab != null)
        {
            FactoryChute chute = Instantiate(chutePrefab);
            chute.DisplayName = "Toy chute 1";
            chute.Place(chuteCell, chuteFacing);
        }

        var path = ConveyorSystem.PlanPath(conveyorFrom, conveyorTo, Dir.East);
        ConveyorSystem.Instance.BuildLine(path);

        if (shippingPrefab != null)
        {
            Dir end = path[path.Count - 1].outSide;
            ShippingPoint shipping = Instantiate(shippingPrefab);
            shipping.Place(conveyorTo + end.Offset(), end);
        }

        if (shredderPrefab != null)
        {
            ShredderMachine shredder = Instantiate(shredderPrefab);
            shredder.Place(shredderCell, Dir.West);
        }
    }
}
