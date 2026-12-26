using System.Linq;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>The numbers of all built fighters and of the computer opponent, for tests that play whole matches.</summary>
    internal static class SixFighters
    {
        private static readonly string[] Files =
            { "marrow-quill", "vesper-lune", "tamsin-rook", "bako-thorne", "isolde-kray", "oriel-dace" };

        public static FighterData[] Load() => Files.Select(file => FighterFile.Parse(Text(file))).ToArray();

        public static FighterData Load(string file) => FighterFile.Parse(Text(file));

        public static MindData LoadMind() => MindFile.Parse(Text("opponent-medium"));

        private static string Text(string file) =>
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text;
    }
}
