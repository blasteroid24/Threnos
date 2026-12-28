using System;
using System.IO;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// A small file that says which installation of the game this is. Android and Apple leave it out of their backups. So when the saved
    /// progress is there and its mark is not, the progress came from a backup and may be older than what is online.
    /// </summary>
    internal sealed class PhoneMark
    {
        private const string FileName = "this-phone.txt";

        private readonly string _path;

        /// <param name="path">Null where nothing makes backups by itself.</param>
        public PhoneMark(string path) => _path = path;

        public static PhoneMark OfThisPhone() => new PhoneMark(FindPath());

        /// <param name="device">From <see cref="SavedProgress.Device"/>.</param>
        public bool IsOf(string device)
        {
            if (_path == null) return true;

            try
            {
                return File.Exists(_path) && File.ReadAllText(_path) == device;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"The mark of this phone cannot be read: {exception.Message}");
                return false;
            }
        }

        /// <summary>When it cannot be written, the next start takes the progress for one from a backup. That loses nothing.</summary>
        public void Write(string device)
        {
            if (_path == null) return;

            try
            {
                File.WriteAllText(_path, device);
#if UNITY_IOS && !UNITY_EDITOR
                UnityEngine.iOS.Device.SetNoBackupFlag(_path);
#endif
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"The mark of this phone cannot be written: {exception.Message}");
            }
        }

        private static string FindPath()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var folder = activity.Call<AndroidJavaObject>("getNoBackupFilesDir");
            return Path.Combine(folder.Call<string>("getAbsolutePath"), FileName);
#elif UNITY_IOS && !UNITY_EDITOR
            return Path.Combine(Application.persistentDataPath, FileName);
#else
            return null;
#endif
        }
    }
}
