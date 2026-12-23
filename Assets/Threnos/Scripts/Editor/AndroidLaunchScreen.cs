#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;

namespace Threnos.Editor
{
    /// <summary>
    /// Puts our app icon and dark background on the screen Android itself shows while the app starts. Unity's own theme
    /// hides the icon and turns black before the first frame, and the Player Settings have no field for either.
    /// The app's styles win over those of Unity's library, so Unity's files stay as they are.
    /// </summary>
    internal sealed class AndroidLaunchScreen : IPostGenerateGradleAndroidProject
    {
        private const string Background =
            "    <item name=\"android:windowBackground\">@color/staticSplashScreenBackgroundColor</item>\n";

        // Android 12 and later draw the icon. Older versions show only the background.
        private const string Icon =
            "    <item name=\"android:windowSplashScreenAnimatedIcon\">@mipmap/app_icon</item>\n" +
            "    <item name=\"android:windowSplashScreenBackground\">@color/staticSplashScreenBackgroundColor</item>\n";

        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string unityLibrary)
        {
            var resources = Path.Combine(unityLibrary, "..", "launcher", "src", "main", "res");
            WriteTheme(Path.Combine(resources, "values"), Background);
            WriteTheme(Path.Combine(resources, "values-v31"), Background + Icon);
        }

        private static void WriteTheme(string folder, string items)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(
                Path.Combine(folder, "launch_screen.xml"),
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<resources>\n" +
                "  <style name=\"BaseUnityGameActivityTheme\" parent=\"Theme.AppCompat.Light.NoActionBar\">\n" +
                items +
                "  </style>\n</resources>\n");
        }
    }
}
#endif
