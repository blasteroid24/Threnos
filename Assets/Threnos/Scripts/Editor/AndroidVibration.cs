#if UNITY_ANDROID
using System;
using System.IO;
using UnityEditor.Android;

namespace Threnos.Editor
{
    /// <summary>Asks Android for the vibration motor. Unity only adds this by itself for its own call, which we do not use.</summary>
    internal sealed class AndroidVibration : IPostGenerateGradleAndroidProject
    {
        private const string Permission = "android.permission.VIBRATE";
        private const string End = "</manifest>";

        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string unityLibrary)
        {
            var path = Path.Combine(unityLibrary, "src", "main", "AndroidManifest.xml");
            var manifest = File.ReadAllText(path);
            if (manifest.Contains(Permission)) return;

            var end = manifest.LastIndexOf(End, StringComparison.Ordinal);
            if (end < 0) throw new InvalidDataException($"No {End} in {path}.");
            File.WriteAllText(path, manifest.Insert(end, $"  <uses-permission android:name=\"{Permission}\" />\n"));
        }
    }
}
#endif
