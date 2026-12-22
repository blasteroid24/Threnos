using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Threnos.Editor
{
    internal static class ProjectChecks
    {
        [MenuItem("Threnos/Check Build Scenes")]
        private static void CheckBuildScenes()
        {
            var missing = EditorBuildSettings.scenes
                .Where(scene => AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) == null)
                .Select(scene => scene.path)
                .ToArray();

            if (missing.Length == 0) Debug.Log("All build scenes exist.");
            else Debug.LogError("Missing build scenes: " + string.Join(", ", missing));
        }
    }
}
