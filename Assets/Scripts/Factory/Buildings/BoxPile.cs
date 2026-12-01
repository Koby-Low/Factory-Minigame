using UnityEngine;

// The pile of empty teacups in the corner. Free and endless: click it to take a cup.
public class BoxPile : FactoryComponent
{
    public static BoxPile Instance { get; private set; }

    [SerializeField] private Box boxPrefab;

    public override bool CanRemove => false;
    public override bool CanMove => false;

    void Awake()
    {
        Instance = this;
        DisplayName = "Boxes";
    }

    public Box TakeBox(Vector3 position) => boxPrefab != null ? Instantiate(boxPrefab, position, Quaternion.identity) : null;
}
