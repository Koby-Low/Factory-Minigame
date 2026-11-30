using UnityEngine;
using UnityEngine.UIElements;

// The game screen's HUD (Game.uxml), like the course's GameUI:
//  - top left: the money, and "+10 €" under it for a moment after each sale
//  - top middle: customer satisfaction: a smiley (sad when it's low), the meter in % and 5 segments, the level
//  - top right: Pause; bottom left: Store
//  - a short message at the top (Toast) and what a click would do at the bottom (the hint)
public class GameUI : MonoBehaviour
{
    public static GameUI Instance { get; private set; }

    [SerializeField] private float gainShowTime = 1.5f;
    [SerializeField] private float toastShowTime = 3f;

    private VisualElement root;
    private Label moneyLabel, gainLabel, satisfactionLabel, levelLabel, toastLabel, hintLabel;
    private VisualElement smiley, sadSmiley;
    private VisualElement[] segments;
    private float gainTimer, toastTimer;

    void Awake()
    {
        Instance = this;
        root = GetComponent<UIDocument>().rootVisualElement;

        moneyLabel = root.Q<Label>("money-label");
        gainLabel = root.Q<Label>("gain-label");
        satisfactionLabel = root.Q<Label>("satisfaction-label");
        levelLabel = root.Q<Label>("level-label");
        toastLabel = root.Q<Label>("toast-label");
        hintLabel = root.Q<Label>("hint-label");
        smiley = root.Q<VisualElement>("smiley");
        sadSmiley = root.Q<VisualElement>("smiley-sad");
        segments = root.Query<VisualElement>(className: "segment").ToList().ToArray();

        root.Q<Button>("store-button").clicked += () => StoreUI.Instance.Toggle();
        root.Q<Button>("pause-button").clicked += () => PauseController.Instance.TogglePause();

        gainLabel.style.opacity = 0f;
        toastLabel.style.opacity = 0f;
    }

    void Start()
    {
        Economy.Instance.Sold += ShowGain;
    }

    void OnDestroy()
    {
        if (Economy.Instance != null) Economy.Instance.Sold -= ShowGain;
    }

    void Update()
    {
        Economy eco = Economy.Instance;
        moneyLabel.text = $"{eco.Money:0} €";

        // Satisfaction: the meter (0-100) as % and as 5 segments that fill up
        float meter = eco.SatisfactionMeter;
        satisfactionLabel.text = $"{meter:0}%";
        levelLabel.text = $"Level {eco.SatisfactionLevel}";
        for (int i = 0; i < segments.Length; i++)
            segments[i].EnableInClassList("segment--full", meter >= (i + 1) * 20f - 10f);
        bool happy = meter >= 30f;
        smiley.style.display = happy ? DisplayStyle.Flex : DisplayStyle.None;
        sadSmiley.style.display = happy ? DisplayStyle.None : DisplayStyle.Flex;

        string hint = BuildController.Instance.IsPlacing ? BuildController.Instance.Hint : PlayerHands.HoverHint;
        hintLabel.text = hint;
        hintLabel.style.display = string.IsNullOrEmpty(hint) ? DisplayStyle.None : DisplayStyle.Flex;

        // Pop-ups fade out (unscaled time, so they also fade while paused)
        gainTimer -= Time.unscaledDeltaTime;
        gainLabel.style.opacity = Mathf.Clamp01(gainTimer / 0.4f);
        toastTimer -= Time.unscaledDeltaTime;
        toastLabel.style.opacity = Mathf.Clamp01(toastTimer / 0.4f);
    }

    // "+10 €" under the money after a sale (red when it cost money)
    private void ShowGain(float money)
    {
        gainLabel.text = money >= 0f ? $"+{money:0.##} €" : $"-{-money:0.##} €";
        gainLabel.EnableInClassList("gain--loss", money < 0f);
        gainTimer = gainShowTime;
    }

    public void Toast(string message)
    {
        toastLabel.text = message;
        toastTimer = toastShowTime;
    }

    // Is the mouse on a part of the UI you can click (so clicks there aren't for the factory)?
    public bool IsPointerOverUI(Vector2 screenPosition)
    {
        if (root.panel == null) return false;
        Vector2 panelPosition = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));
        VisualElement picked = root.panel.Pick(panelPosition);
        return picked != null && picked != root;
    }
}
