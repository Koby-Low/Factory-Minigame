using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

// The pause menu (based on the course's PauseController): Esc or the Pause button stops the game
// (Time.timeScale = 0) and shows Resume and End game (the end screen with your score, then back to the main menu;
// Quit is in the main menu). The game also starts paused, behind the How to play screen, until you click Start.
public class PauseController : MonoBehaviour
{
    public static PauseController Instance { get; private set; }

    [SerializeField] private InputActionReference pauseAction;
    private VisualElement pauseMenu, intro;
    private Button resumeButton, endGameButton, startButton;

    private bool isPaused = false;
    public bool IsPaused => isPaused;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        var root = GetComponent<UIDocument>().rootVisualElement;

        pauseMenu = root.Q<VisualElement>("pause-menu");
        resumeButton = root.Q<Button>("resume-button");
        endGameButton = root.Q<Button>("end-game-button");
        intro = root.Q<VisualElement>("intro");
        startButton = root.Q<Button>("intro-start-button");

        resumeButton.clicked += ResumeGame;
        endGameButton.clicked += EndGame;
        startButton.clicked += ResumeGame;

        // Start paused, with How to play on screen
        pauseMenu.style.display = DisplayStyle.None;
        isPaused = true;
        Time.timeScale = 0f;
        intro.style.display = DisplayStyle.Flex;
    }

    void OnEnable()
    {
        pauseAction.action.Enable();
        pauseAction.action.performed += PauseGame;
    }

    void OnDisable()
    {
        pauseAction.action.performed -= PauseGame;
    }

    void PauseGame(InputAction.CallbackContext context) => TogglePause();

    public void TogglePause()
    {
        if (EndScreen.Instance.IsShowing) return;   // the game is over
        if (isPaused)
            ResumeGame();
        else
        {
            isPaused = true;
            Time.timeScale = 0f;
            pauseMenu.style.display = DisplayStyle.Flex;
        }
    }

    void ResumeGame()
    {
        isPaused = false;
        Time.timeScale = 1f;
        pauseMenu.style.display = DisplayStyle.None;
        intro.style.display = DisplayStyle.None;
    }

    // Ends the game: the end screen with the stats (the game stays paused behind it)
    void EndGame()
    {
        pauseMenu.style.display = DisplayStyle.None;
        EndScreen.Instance.Show();
    }

    public static void MainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }

    public static void QuitGame()
    {
        Debug.Log("Quit game pressed!");

        #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
        #else
            Application.Quit();
        #endif
    }
}
