using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Threnos.Editor
{
    /// <summary>
    /// Play starts with the first scene of the build, whichever scene is open, just like the game itself. Turn it off to
    /// play the open scene, such as the white training room. Each person keeps their own choice.
    /// </summary>
    internal static class PlayFromStart
    {
        private const string Path = "Threnos/Play From Loading";

        // In UserSettings, which is not in Git.
        private const string Setting = "Threnos.PlayFromStart";
        private const string Off = "off";

        // The test runner presses Play in a scene of its own, and has to stay there.
        private const string TestScenePrefix = "InitTestScene";

        private static bool IsOn
        {
            get => EditorUserSettings.GetConfigValue(Setting) != Off;
            set => EditorUserSettings.SetConfigValue(Setting, value ? "on" : Off);
        }

        [InitializeOnLoadMethod]
        private static void Listen()
        {
            EditorApplication.playModeStateChanged -= ChooseScene;
            EditorApplication.playModeStateChanged += ChooseScene;
        }

        private static void ChooseScene(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode) return;

            var isTest = SceneManager.GetActiveScene().name.StartsWith(TestScenePrefix, System.StringComparison.Ordinal);
            EditorSceneManager.playModeStartScene = IsOn && !isTest ? FirstScene() : null;
        }

        private static SceneAsset FirstScene()
        {
            var scenes = EditorBuildSettings.scenes;
            var scene = scenes.Length > 0 ? AssetDatabase.LoadAssetAtPath<SceneAsset>(scenes[0].path) : null;
            if (scene == null) Debug.LogError("The build has no first scene, so Play starts with the open one.");
            return scene;
        }

        [MenuItem(Path)]
        private static void Toggle() => IsOn = !IsOn;

        [MenuItem(Path, validate = true)]
        private static bool ShowState()
        {
            Menu.SetChecked(Path, IsOn);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
