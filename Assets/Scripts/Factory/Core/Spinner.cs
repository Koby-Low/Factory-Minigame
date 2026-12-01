using UnityEngine;

public class Spinner : MonoBehaviour
{
    public float degreesPerSecond = 90f;

    void Update() => transform.Rotate(Vector3.up, degreesPerSecond * Time.deltaTime, Space.World);
}
