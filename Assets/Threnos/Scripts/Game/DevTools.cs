namespace Threnos.Game
{
    /// <summary>
    /// Whether the test keys, test buttons and readout are in the game. A Development Build has them, and one made with
    /// THRENOS_TEST_BUILD, which runs as fast as the game that players get. A normal build never does. In the Editor the menu
    /// Threnos > Dev Tools decides, and each person keeps their own choice.
    /// </summary>
    internal static class DevTools
    {
#if UNITY_EDITOR
        // In UserSettings, which is not in Git.
        private const string Setting = "Threnos.DevTools";
        private const string Off = "off";

        public static bool AreOn
        {
            get => UnityEditor.EditorUserSettings.GetConfigValue(Setting) != Off;
            set => UnityEditor.EditorUserSettings.SetConfigValue(Setting, value ? "on" : Off);
        }
#elif DEVELOPMENT_BUILD || THRENOS_TEST_BUILD
        public static bool AreOn => true;
#else
        public static bool AreOn => false;
#endif
    }
}
