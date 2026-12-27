#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Asks the phone for a screen that shows 60 pictures a second. On a screen with 90 or 144, the 60 of the fight never fit evenly. The
    /// phone may refuse, and <see cref="FrameRate"/> then takes what there is.
    /// </summary>
    internal static class AndroidScreen
    {
        public static void Ask(float picturesPerSecond)
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            var activity = player.GetStatic<AndroidJavaObject>("currentActivity");

            // Android only lets its own thread touch the window.
            activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                using (activity)
                using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                using (var wishes = window.Call<AndroidJavaObject>("getAttributes"))
                {
                    wishes.Set("preferredRefreshRate", picturesPerSecond);
                    window.Call("setAttributes", wishes);
                }
            }));
        }
    }
}
#endif
