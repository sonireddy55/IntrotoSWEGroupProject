using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Editor menus for Soni's PBI 10 and PBI 14 work. Both are safe to run more than once.
//   Mirror > Wire Logout Button: adds LogoutController to the MainMenu SceneManager object and
//     points LogoutButton at LogoutController.Logout (replacing the old GoToLogin shortcut).
//   Mirror > Create Save And Logout Test Scene: makes Assets/Scenes/Tests/SaveAndLogoutTests.unity.
public static class MirrorLogoutWiring
{
    private const string MainMenuScene = "Assets/Scenes/MainMenu.unity";
    private const string TestScene = "Assets/Scenes/Tests/SaveAndLogoutTests.unity";

    [MenuItem("Mirror/Wire Logout Button")]
    public static void WireLogout()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("Stop Play mode first."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = EditorSceneManager.OpenScene(MainMenuScene, OpenSceneMode.Single);
        GameObject manager = Find(scene, "SceneManager");
        GameObject buttonObject = Find(scene, "LogoutButton");
        if (manager == null || buttonObject == null)
        {
            Debug.LogError("MirrorLogoutWiring: MainMenu is missing SceneManager or LogoutButton. Nothing changed.");
            return;
        }
        Button button = buttonObject.GetComponent<Button>();
        if (button == null)
        {
            Debug.LogError("MirrorLogoutWiring: LogoutButton has no Button component. Nothing changed.");
            return;
        }

        LogoutController logout = manager.GetComponent<LogoutController>();
        if (logout == null) logout = manager.AddComponent<LogoutController>();

        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            string method = button.onClick.GetPersistentMethodName(i);
            Object target = button.onClick.GetPersistentTarget(i);
            bool oldShortcut = target is SceneNavigation && method == nameof(SceneNavigation.GoToLogin);
            bool alreadyWired = target == logout && method == nameof(LogoutController.Logout);
            if (oldShortcut || alreadyWired)
                UnityEventTools.RemovePersistentListener(button.onClick, i);
        }
        UnityEventTools.AddPersistentListener(button.onClick, logout.Logout);

        EditorUtility.SetDirty(button);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"MirrorLogoutWiring: LogoutButton -> LogoutController.Logout ({button.onClick.GetPersistentEventCount()} listener(s)).");
    }

    [MenuItem("Mirror/Create Save And Logout Test Scene")]
    public static void CreateTestScene()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("Stop Play mode first."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("SaveAndLogoutTest").AddComponent<SaveAndLogoutTest>();
        EditorSceneManager.SaveScene(scene, TestScene);
        Debug.Log("MirrorLogoutWiring: created " + TestScene + ". Press Play and read the Console.");
    }

    private static GameObject Find(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        return null;
    }
}
