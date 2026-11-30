using UnityEngine;

// Takes boxes in from the back, left and right, and sends them all out of the front. The opposite of a splitter.
// Looks like a clock standing over a little house (MachineHouse opens its doors); the cups leave under the clock's
// face. Its hands start at six o'clock (tea time) and the minute hand ticks on one minute for every cup.
public class Merger : ConveyorMachine
{
    [Tooltip("Turn about their local Z (the clock face's forward); positive is clockwise seen from the front.")]
    [SerializeField] private Transform minuteHand;
    [SerializeField] private Transform hourHand;

    private float minutes;          // shown
    private float targetMinutes;    // where the hands are going

    public override string GroupName => "Mergers";
    public override bool AcceptsFrom(Dir side) => side != Forward;

    public override Dir? ChooseExit(ConveyorItem item) => Forward;

    public override void OnItemAtCenter(ConveyorItem item) => targetMinutes += 1f;

    void Update()
    {
        if (minuteHand == null && hourHand == null) return;
        // A quick tick (faster when several cups came at once)
        minutes = Mathf.MoveTowards(minutes, targetMinutes, Time.deltaTime * Mathf.Max(8f, (targetMinutes - minutes) * 6f));
        if (minuteHand != null) minuteHand.localRotation = Quaternion.Euler(0f, 0f, minutes * 6f);
        if (hourHand != null) hourHand.localRotation = Quaternion.Euler(0f, 0f, 180f + minutes * 0.5f);   // starts at six
    }
}
