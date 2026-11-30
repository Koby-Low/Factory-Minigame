using UnityEditor;
using UnityEditor.SceneManagement;

// Editor only: pressing Play always starts from the MainMenu scene, like the build does, whichever scene is open.
[InitializeOnLoad]
public static class StartFromMainMenu
{
    static StartFromMainMenu()
    {
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/MainMenu.unity");
    }
}
