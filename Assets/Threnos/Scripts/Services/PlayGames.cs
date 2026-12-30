using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Threnos.Services
{
    /// <summary>
    /// Google Play Games, which only Android has. It is used for achievements and nothing else: who the player is and what they have done
    /// stays with <see cref="PlayerAccount"/>, so that it works the same on every device.
    /// </summary>
    public sealed class PlayGames : IAchievements
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private const string JavaClass = "com.threnos.playgames.PlayGamesAchievements";

        public bool AreOffered => true;

        public void Unlock(string[] ids)
        {
            using var activity = Activity();
            using var games = new AndroidJavaClass(JavaClass);
            games.CallStatic("unlock", activity, ids);
        }

        public void Raise(string[] ids, int[] steps)
        {
            using var activity = Activity();
            using var games = new AndroidJavaClass(JavaClass);
            games.CallStatic("raise", activity, ids, steps);
        }

        public Task<bool> ShowAsync()
        {
            var answer = new TaskCompletionSource<bool>();
            using var activity = Activity();
            using var games = new AndroidJavaClass(JavaClass);
            games.CallStatic("show", activity, new Listener(answer));
            return answer.Task;
        }

        private static AndroidJavaObject Activity()
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        /// <summary>Android calls it from a thread of its own.</summary>
        private sealed class Listener : AndroidJavaProxy
        {
            private readonly TaskCompletionSource<bool> _answer;

            public Listener(TaskCompletionSource<bool> answer) : base(JavaClass + "$Listener") => _answer = answer;

            // The names are those of the Java interface.
            public void onShown() => _answer.TrySetResult(true);

            public void onNotSignedIn() => _answer.TrySetResult(false);

            public void onFault(string message)
            {
                Debug.LogWarning($"Play Games: {message}");
                _answer.TrySetException(new AccountException(AccountProblem.Unknown, new InvalidOperationException(message)));
            }
        }
#else
        public bool AreOffered => false;

        public void Unlock(string[] ids) => throw NotHere();

        public void Raise(string[] ids, int[] steps) => throw NotHere();

        public Task<bool> ShowAsync() => throw NotHere();

        private static Exception NotHere() => new PlatformNotSupportedException("Google Play Games is only on Android.");
#endif
    }
}
