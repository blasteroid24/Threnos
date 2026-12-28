using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>The table of texts of the game, for tests that read what a player reads.</summary>
    internal static class EnglishTexts
    {
        public const string File = "Assets/Threnos/Texts/en.json";

        public static Texts Load() => Texts.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(File).text);
    }
}
