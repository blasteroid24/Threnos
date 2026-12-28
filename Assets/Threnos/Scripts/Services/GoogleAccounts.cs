using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Threnos.Services
{
    /// <summary>Google's own list of accounts on the device. Only Android has it.</summary>
    internal static class GoogleAccounts
    {
        /// <summary>
        /// The web client of the game's project in the Google Cloud Console. It is no secret: every copy of the game carries it. While it
        /// is empty, signing in with Google is not offered.
        /// </summary>
        private const string WebClientId = "442352972631-6s31fh2guh6sp29k9ohnh9np07lrbggh.apps.googleusercontent.com";

#if UNITY_ANDROID && !UNITY_EDITOR
        private const string JavaClass = "com.threnos.google.GoogleSignIn";

        public static bool AreOffered => WebClientId.Length > 0;

        /// <returns>Google's proof of who the player is. Unity checks it.</returns>
        /// <exception cref="AccountException">Nobody was chosen, and why.</exception>
        public static Task<string> AskAsync()
        {
            var answer = new TaskCompletionSource<string>();
            using var activity = Activity();
            using var google = new AndroidJavaClass(JavaClass);
            google.CallStatic("ask", activity, WebClientId, new Listener(answer));
            return answer.Task;
        }

        /// <summary>So that the next player is asked which account they want.</summary>
        public static void Forget()
        {
            if (!AreOffered) return;

            using var activity = Activity();
            using var google = new AndroidJavaClass(JavaClass);
            google.CallStatic("forget", activity);
        }

        private static AndroidJavaObject Activity()
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        /// <summary>Android calls it from a thread of its own. Whoever waits goes on in Unity's.</summary>
        private sealed class Listener : AndroidJavaProxy
        {
            private readonly TaskCompletionSource<string> _answer;

            public Listener(TaskCompletionSource<string> answer) : base(JavaClass + "$Listener") => _answer = answer;

            // The names are those of the Java interface.
            public void onToken(string token) => _answer.TrySetResult(token);

            public void onFault(string kind, string message)
            {
                // Google says "cancelled" too when the signing key of the game is not known to it, so the words matter.
                Debug.LogWarning($"Google: {kind}. {message}");
                _answer.TrySetException(new AccountException(ProblemOf(kind), new InvalidOperationException(message)));
            }

            private static AccountProblem ProblemOf(string kind) => kind switch
            {
                "cancelled" => AccountProblem.Cancelled,
                "no-google" => AccountProblem.NoGoogle,
                _ => AccountProblem.Unknown,
            };
        }
#else
        public static bool AreOffered => false;

        public static Task<string> AskAsync() => throw new PlatformNotSupportedException("Google's accounts are only on Android.");

        public static void Forget()
        {
        }
#endif
    }
}
