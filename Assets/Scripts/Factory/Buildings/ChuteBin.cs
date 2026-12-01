using System.Collections.Generic;
using UnityEngine;

// The bin a chute drops its toys into. Takes up the cell in front of the chute.
public class ChuteBin : MonoBehaviour
{
    public FactoryChute Chute { get; private set; }
    public Vector2Int Cell { get; private set; }

    private readonly Collider[] hits = new Collider[128];
    private readonly HashSet<GameObject> found = new HashSet<GameObject>();

    public void Init(FactoryChute chute, Vector2Int cell)
    {
        Chute = chute;
        Cell = cell;
        FactoryGrid.Instance.Occupy(cell, this);
    }

    // Toys lying in (or just above) the bin
    public List<GameObject> GetToys()
    {
        float size = FactoryGrid.Instance.CellSize;
        Vector3 center = FactoryGrid.Instance.CellCenter(Cell) + Vector3.up * 2.5f;
        int count = Physics.OverlapBoxNonAlloc(center, new Vector3(size * 0.5f, 2.5f, size * 0.5f), hits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

        found.Clear();
        var result = new List<GameObject>();
        for (int i = 0; i < count; i++)
        {
            Toy toy = hits[i].GetComponentInParent<Toy>();
            if (toy != null && !toy.Locked && toy.gameObject != PlayerHands.HeldObject && found.Add(toy.gameObject)) result.Add(toy.gameObject);
        }
        return result;
    }

    public int CountToys() => GetToys().Count;

    // An automatic boxer takes the bin's place
    public void SetReplaced(bool replaced)
    {
        gameObject.SetActive(!replaced);
        if (replaced) FactoryGrid.Instance.Release(Cell, this);
        else FactoryGrid.Instance.Occupy(Cell, this);
    }
}
