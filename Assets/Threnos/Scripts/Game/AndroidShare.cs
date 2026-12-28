#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Android's own list of apps to send a text with.</summary>
    internal static class AndroidShare
    {
        /// <param name="title">Above the list.</param>
        public static void Send(string text, string title)
        {
            using var intents = new AndroidJavaClass("android.content.Intent");
            using var intent = new AndroidJavaObject("android.content.Intent", intents.GetStatic<string>("ACTION_SEND"));
            using var typed = intent.Call<AndroidJavaObject>("setType", "text/plain");
            using var filled = intent.Call<AndroidJavaObject>("putExtra", intents.GetStatic<string>("EXTRA_TEXT"), text);
            using var chooser = intents.CallStatic<AndroidJavaObject>("createChooser", intent, title);
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            activity.Call("startActivity", chooser);
        }
    }
}
#endif
