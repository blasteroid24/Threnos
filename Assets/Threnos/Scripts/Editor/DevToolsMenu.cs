using Threnos.Game;
using UnityEditor;

namespace Threnos.Editor
{
    /// <summary>Switches between the developer's view and exactly what a player gets.</summary>
    internal static class DevToolsMenu
    {
        private const string Path = "Threnos/Dev Tools";

        [MenuItem(Path)]
        private static void Toggle() => DevTools.AreOn = !DevTools.AreOn;

        /// <summary>Read when Play starts, so it cannot be changed during it.</summary>
        [MenuItem(Path, validate = true)]
        private static bool ShowState()
        {
            Menu.SetChecked(Path, DevTools.AreOn);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
