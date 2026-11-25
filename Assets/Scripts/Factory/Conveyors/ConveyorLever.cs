using UnityEngine;

// The lever at the start of a conveyor line. Click it (standing close) to stop or start that line.
public class ConveyorLever : MonoBehaviour, IClickable
{
    [Tooltip("The part that tilts.")]
    [SerializeField] private Transform handle;
    [SerializeField] private float onAngle = -35f;
    [SerializeField] private float offAngle = 35f;
    [SerializeField] private Renderer lamp;

    public ConveyorLine Line { get; set; }
    public bool NeedsReach => true;

    public void OnClicked()
    {
        if (Line != null) Line.ToggleRunning();
    }

    public void SetOn(bool on)
    {
        if (handle != null) handle.localRotation = Quaternion.Euler(on ? onAngle : offAngle, 0f, 0f);
        if (lamp != null)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", on ? new Color(0.2f, 0.9f, 0.3f) : new Color(0.9f, 0.15f, 0.1f));
            lamp.SetPropertyBlock(block);
        }
    }
}
