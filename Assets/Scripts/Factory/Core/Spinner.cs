using UnityEngine;

// Keeps turning about the world's up axis (the spiral under a discounted or damaged teacup)
public class Spinner : MonoBehaviour
{
    public float degreesPerSecond = 90f;

    void Update() => transform.Rotate(Vector3.up, degreesPerSecond * Time.deltaTime, Space.World);
}
