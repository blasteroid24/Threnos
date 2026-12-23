namespace Threnos.Game
{
    /// <summary>What Android does with the back button on the first screen of an app: the app stays open behind the home
    /// screen, and comes back as it was.</summary>
    internal static class AppExit
    {
        public static void GoHome()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new UnityEngine.AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<UnityEngine.AndroidJavaObject>("currentActivity");
            activity.Call<bool>("moveTaskToBack", true);
#endif
        }
    }
}
