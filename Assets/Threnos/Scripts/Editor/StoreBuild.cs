using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Threnos.Editor
{
    /// <summary>Builds the app bundle for Google Play, with tools/store.sh. It has no test buttons, and it is signed afterwards, so
    /// the password of the key never comes near Unity.</summary>
    internal static class StoreBuild
    {
        private const string FileArgument = "-storeFile";
        private const string CodeArgument = "-storeCode";

        private static void Run()
        {
            var file = ReadArgument(FileArgument);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
            EditorUserBuildSettings.buildAppBundle = true;
            PlayerSettings.Android.bundleVersionCode = int.Parse(ReadArgument(CodeArgument));

            var summary = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = file,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            }).summary;
            if (summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"The build for the store ended as {summary.result} with {summary.totalErrors} errors.");
        }

        private static string ReadArgument(string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            var place = Array.IndexOf(arguments, name);
            if (place < 0 || place + 1 >= arguments.Length) throw new ArgumentException($"{name} is missing. Use tools/store.sh.");

            return arguments[place + 1];
        }
    }
}
