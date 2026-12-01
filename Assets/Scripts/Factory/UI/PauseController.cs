using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class PauseController : MonoBehaviour
{
    public static PauseController Instance { get; private set; }

    [SerializeField] private InputActionReference pauseAction;
    private VisualElement pauseMenu, intro;
    private Button resumeButton, endGameButton, startButton;

    private bool isPaused;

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
        if (EndScreen.Instance.IsShowing) return;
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
