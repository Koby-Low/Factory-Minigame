using UnityEngine;
using UnityEngine.UIElements;

// The end screen (from the pause menu's End game): the score (all the money earned), the best score so far, and
// the stats of this game. The best score is saved with PlayerPrefs.
public class EndScreen : MonoBehaviour
{
    public static EndScreen Instance { get; private set; }

    private VisualElement screen;
    private Label scoreLabel, highScoreLabel, statsLabel;

    public bool IsShowing => screen.style.display == DisplayStyle.Flex;

    void Awake()
    {
        Instance = this;
        var root = GetComponent<UIDocument>().rootVisualElement;
        screen = root.Q<VisualElement>("end-screen");
        scoreLabel = root.Q<Label>("end-score-label");
        highScoreLabel = root.Q<Label>("end-high-score-label");
        statsLabel = root.Q<Label>("end-stats-label");
        root.Q<Button>("end-main-menu-button").clicked += PauseController.MainMenu;
        root.Q<Button>("end-quit-button").clicked += PauseController.QuitGame;
        screen.style.display = DisplayStyle.None;
    }

    public void Show()
    {
        Time.timeScale = 0f;
        Economy eco = Economy.Instance;
        float previousBest = Economy.HighScore;
        bool newBest = eco.SaveHighScore();

        scoreLabel.text = $"Score: {eco.Score:0} €";
        highScoreLabel.text = newBest ? "A new best score!" : $"Best score: {previousBest:0} €";

        int minutes = Mathf.FloorToInt(eco.PlayTime / 60f), seconds = Mathf.FloorToInt(eco.PlayTime % 60f);
        statsLabel.text =
            $"Time played: {minutes}:{seconds:00}\n" +
            $"Teacups sold: {eco.CupsSold}\n" +
            $"- good: {eco.GoodSold} (of which golden: {eco.GoldenSold})\n" +
            $"- discounted: {eco.ReducedSold}\n" +
            $"- damaged: {eco.DamagedSold}\n" +
            $"- empty: {eco.EmptySold}\n" +
            $"Best customer satisfaction: level {eco.BestLevel}";
        screen.style.display = DisplayStyle.Flex;
    }
}
