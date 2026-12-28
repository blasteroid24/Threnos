using System.Collections.Generic;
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

        /// <summary>The computer opponent as it plays this fighter.</summary>
        public static MindData LoadMind(string file = "marrow-quill") => MindFile.Parse(Text("opponent-medium"), Text($"Habits/{file}"));

        /// <summary>The same for all of them, by the fighter's id. Files can only be read before a test goes to work on several threads.</summary>
        public static Dictionary<string, MindData> LoadMinds() => Files.ToDictionary(file => file, LoadMind);

        public static string Text(string file) =>
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text;
    }
}
