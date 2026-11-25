using System.Collections;
using UnityEngine;

// Put this on the chute object.
// Spits out a batch of random toys from the bottom of the chute.
public class ToyChute : MonoBehaviour
{
    [Header("Toys")]
    [Tooltip("Toy prefabs to pick from. Only prefabs tagged with the tag below are used.")]
    [SerializeField] private GameObject[] toyPrefabs;
    [SerializeField] private string toyTag = "Toy";   // tags are case-sensitive

    [Header("Spawning")]
    [SerializeField] private int toysPerBatch = 5;
    [SerializeField] private float timeBetweenToys = 0.4f;
    [SerializeField] private bool spawnOnStart = true;

    [Tooltip("Optional: an empty child placed at the chute's opening. Leave empty to use the bottom of the chute's mesh.")]
    [SerializeField] private Transform spawnPoint;

    [Header("Launch")]
    [Tooltip("Direction the toys are pushed out, in the chute's local space. (0,-1,0) = straight down out of the bottom.")]
    [SerializeField] private Vector3 localLaunchDirection = new Vector3(0f, -1f, 0f);
    [SerializeField] private float launchSpeed = 2f;
    [SerializeField] private float randomSpin = 3f;

    private bool isSpawning;

    void Start()
    {
        if (spawnOnStart)
        {
            SpawnBatch();
        }
    }

    // Call this from other scripts (e.g. GameManager at the start of a shift)
    public void SpawnBatch()
    {
        if (!isSpawning)
        {
            StartCoroutine(SpawnRoutine(toysPerBatch));
        }
    }

    private IEnumerator SpawnRoutine(int count)
    {
        isSpawning = true;

        for (int i = 0; i < count; i++)
        {
            SpawnOne();
            yield return new WaitForSeconds(timeBetweenToys);
        }

        isSpawning = false;
    }

    private void SpawnOne()
    {
        GameObject prefab = PickRandomToy();
        if (prefab == null) return;

        Vector3 position = GetSpawnPosition();
        Quaternion rotation = Random.rotation;

        GameObject toy = Instantiate(prefab, position, rotation);

        // Push every Rigidbody of the toy (works for ragdolls and single-body toys)
        Vector3 launchVelocity = transform.TransformDirection(localLaunchDirection.normalized) * launchSpeed;
        Vector3 spin = Random.insideUnitSphere * randomSpin;

        foreach (Rigidbody rb in toy.GetComponentsInChildren<Rigidbody>())
        {
            rb.linearVelocity = launchVelocity;   // use .velocity in Unity 2022 or older
            rb.angularVelocity = spin;
        }

        // Later: randomise defects here, e.g. toy.GetComponent<Toy>()?.Randomise();
    }

    private GameObject PickRandomToy()
    {
        if (toyPrefabs == null || toyPrefabs.Length == 0)
        {
            Debug.LogWarning("ToyChute: no toy prefabs assigned.", this);
            return null;
        }

        // Try a few times to find a prefab with the right tag
        for (int attempt = 0; attempt < 10; attempt++)
        {
            GameObject candidate = toyPrefabs[Random.Range(0, toyPrefabs.Length)];
            if (candidate != null && candidate.CompareTag(toyTag))
            {
                return candidate;
            }
        }

        Debug.LogWarning($"ToyChute: none of the prefabs are tagged '{toyTag}'.", this);
        return null;
    }

    private Vector3 GetSpawnPosition()
    {
        if (spawnPoint != null)
        {
            return spawnPoint.position;
        }

        // Bottom centre of the chute's mesh, slightly below so toys don't spawn inside it
        Renderer rend = GetComponent<Renderer>();
        if (rend != null)
        {
            Bounds b = rend.bounds;
            return new Vector3(b.center.x, b.min.y - 0.3f, b.center.z);
        }

        return transform.position;
    }

    // Shows the spawn spot and launch direction in the Scene view
    void OnDrawGizmosSelected()
    {
        Vector3 pos = GetSpawnPosition();
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(pos, 0.15f);
        Gizmos.DrawRay(pos, transform.TransformDirection(localLaunchDirection.normalized));
    }
}

