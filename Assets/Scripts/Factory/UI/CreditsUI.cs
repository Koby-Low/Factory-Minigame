using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;

// The credits screen: who made the game and every asset used (the text is in Credits.uxml). Back goes to the menu.
public class CreditsUI : MonoBehaviour
{
    void Start()
    {
        var root = GetComponent<UIDocument>().rootVisualElement;
        root.Q<Button>("back-button").clicked += () => SceneManager.LoadScene("MainMenu");
    }
}
