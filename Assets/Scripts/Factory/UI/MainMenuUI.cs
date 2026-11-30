using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;

// The main menu (the course's UIController): Start, Credits and Quit.
public class MainMenuUI : MonoBehaviour
{
    private Button startButton, creditsButton, quitButton;

    void Start()
    {
        var root = GetComponent<UIDocument>().rootVisualElement;

        startButton = root.Q<Button>("start-button");
        creditsButton = root.Q<Button>("credits-button");
        quitButton = root.Q<Button>("quit-button");

        startButton.clicked += StartButtonPressed;
        creditsButton.clicked += CreditsButtonPressed;
        quitButton.clicked += QuitButtonPressed;

        float best = Economy.HighScore;
        root.Q<Label>("high-score-label").text = best > 0f ? $"Best score: {best:0} €" : "";
    }

    void StartButtonPressed()
    {
        SceneManager.LoadScene("Game");
    }

    void CreditsButtonPressed()
    {
        SceneManager.LoadScene("Credits");
    }

    void QuitButtonPressed() => PauseController.QuitGame();
}
