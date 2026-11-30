using System.Collections.Generic;
using UnityEngine;

// The factory's sounds. Lives on the Factory object.
//  - Ambient: a quiet loop in the background.
//  - Cards: one card sound for all belts together (not one per card), once each time a whole card has come up out of
//    the floor (a card length plus the gap between cards, at the belt speed), so faster belts play it more often, and
//    a little higher; silent when every belt is stopped.
//  - One-off sounds in the world (doors, a cup breaking, the mirror, a hat out of the teapot): Play(sound, position).
// The listener follows the player (turned the way the camera looks), so things near you are loudest, even though the
// camera itself is high above the floor.
public class FactoryAudio : MonoBehaviour
{
    public enum Sound { DoorOpen, DoorClose, CupBreak, MirrorGood, MirrorBad, HatSpawn }

    public static FactoryAudio Instance { get; private set; }

    [Header("Clips")]
    [SerializeField] private AudioClip ambient;
    [SerializeField] private AudioClip card;
    [SerializeField] private AudioClip doorOpen;
    [SerializeField] private AudioClip doorClose;
    [SerializeField] private AudioClip cupBreak;
    [SerializeField] private AudioClip mirrorGood;
    [SerializeField] private AudioClip mirrorBad;
    [SerializeField] private AudioClip hatSpawn;

    [Header("Volumes")]
    [Range(0f, 1f)] [SerializeField] private float ambientVolume = 0.25f;
    [Range(0f, 1f)] [SerializeField] private float cardVolume = 0.3f;
    [Range(0f, 1f)] [SerializeField] private float doorVolume = 0.5f;
    [Range(0f, 1f)] [SerializeField] private float breakVolume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float mirrorVolume = 0.7f;
    [Range(0f, 1f)] [SerializeField] private float hatVolume = 0.6f;

    [Header("Listener")]
    [Tooltip("The listener stays here (the player), turned the way the camera looks.")]
    [SerializeField] private Transform listenerTarget;
    [SerializeField] private float listenerHeight = 1.5f;
    [Tooltip("World sounds are full volume within this distance of the listener and silent beyond the max.")]
    [SerializeField] private float minDistance = 5f;
    [SerializeField] private float maxDistance = 35f;

    private AudioSource ambientSource, cardSource;
    private readonly List<AudioSource> pool = new List<AudioSource>();
    private Transform listener;
    private float cardTimer;
    private readonly int[] played = new int[6];

    // How often each sound has played (and the card loop: CardsPlayed), for testing
    public int TimesPlayed(Sound sound) => played[(int)sound];
    public int CardsPlayed { get; private set; }

    void Awake()
    {
        Instance = this;

        // One listener, on our own object (the camera's is switched off)
        foreach (AudioListener other in FindObjectsByType<AudioListener>()) other.enabled = false;
        listener = new GameObject("Audio Listener").transform;
        listener.SetParent(transform, false);
        listener.gameObject.AddComponent<AudioListener>();

        ambientSource = MakeSource("Ambient", 0f);
        ambientSource.clip = ambient;
        ambientSource.loop = true;
        ambientSource.volume = ambientVolume;
        if (ambient != null) ambientSource.Play();
        cardSource = MakeSource("Cards", 0f);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // A sound at a spot in the factory (a little different in pitch each time, so repeats don't sound the same)
    public static void Play(Sound sound, Vector3 position, float pitch = 1f)
    {
        if (Instance == null) return;
        Instance.PlayAt(sound, position, pitch);
    }

    private void PlayAt(Sound sound, Vector3 position, float pitch)
    {
        AudioClip clip;
        float volume;
        switch (sound)
        {
            case Sound.DoorOpen: clip = doorOpen; volume = doorVolume; break;
            case Sound.DoorClose: clip = doorClose; volume = doorVolume; break;
            case Sound.CupBreak: clip = cupBreak; volume = breakVolume; break;
            case Sound.MirrorGood: clip = mirrorGood; volume = mirrorVolume; break;
            case Sound.MirrorBad: clip = mirrorBad; volume = mirrorVolume; break;
            default: clip = hatSpawn; volume = hatVolume; break;
        }
        if (clip == null) return;
        played[(int)sound]++;

        AudioSource source = FreeSource();
        source.transform.position = position;
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch * Random.Range(0.95f, 1.05f);
        source.Play();
    }

    void LateUpdate()
    {
        // The listener: at the player, facing the way the camera looks (so left and right on screen sound left and right)
        Camera cam = Camera.main;
        Vector3 at = listenerTarget != null ? listenerTarget.position : cam != null ? cam.transform.position : transform.position;
        float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
        listener.SetPositionAndRotation(at + Vector3.up * listenerHeight, Quaternion.Euler(0f, yaw, 0f));

        UpdateCards();
    }

    // The cards: one sound for all belts each time a new card has fully come up, higher the faster they run
    private void UpdateCards()
    {
        if (card == null || ConveyorSystem.Instance == null) return;
        float speed = 0f;
        foreach (ConveyorLine line in ConveyorSystem.Instance.Lines)
            if (line != null && line.Tiles.Count > 0) speed = Mathf.Max(speed, line.Speed);
        if (speed <= 0f) { cardTimer = 0f; return; }   // every belt stopped: no cards moving

        float faster = speed / Mathf.Max(0.01f, ConveyorSystem.Instance.BaseSpeed);   // 1 at base speed, 6 at the max
        float interval = (ConveyorSystem.Instance.CardLength + ConveyorSystem.Instance.CardGap) / speed;   // one card coming up
        cardTimer += Time.deltaTime;
        if (cardTimer < interval) return;
        cardTimer = Mathf.Min(cardTimer - interval, interval);
        cardSource.pitch = Mathf.Pow(faster, 0.27f) * Random.Range(0.97f, 1.03f);
        cardSource.PlayOneShot(card, cardVolume);
        CardsPlayed++;
    }

    private AudioSource FreeSource()
    {
        foreach (AudioSource s in pool) if (!s.isPlaying) return s;
        AudioSource source = MakeSource("Sound " + pool.Count, 0.85f);
        pool.Add(source);
        return source;
    }

    // spatial 0 = the same everywhere (ambient, cards), 1 = fully in the world
    private AudioSource MakeSource(string name, float spatial)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatial;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.dopplerLevel = 0f;
        return source;
    }
}
