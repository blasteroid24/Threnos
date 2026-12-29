using System;
using System.IO;
using System.Linq;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Editor
{
    /// <summary>Plays the balance table with every fighter that has a file of habits. From the menu, or with tools/balance.sh.</summary>
    internal static class BalanceMenu
    {
        public const string Data = "Assets/Threnos/Data";

        /// <summary>Enough for about two points up or down by chance.</summary>
        private const int UsualMatches = 2000;
        private const string MatchesArgument = "-matches";
        private const string Result = "Logs/balance.md";

        /// <summary>The ids of all fighters the computer can play.</summary>
        public static string[] FindFighters() => Directory.GetFiles($"{Data}/Habits", "*.json")
            .Select(Path.GetFileNameWithoutExtension)
            .OrderBy(file => file, StringComparer.Ordinal)
            .ToArray();

        public static FighterData LoadFighter(string file) => FighterFile.Parse(File.ReadAllText($"{Data}/{file}.json"));

        public static MindData LoadMind(string file) =>
            MindFile.Parse(File.ReadAllText($"{Data}/opponent-medium.json"), File.ReadAllText($"{Data}/Habits/{file}.json"));

        [MenuItem("Threnos/Balance Table")]
        private static void Run()
        {
            var files = FindFighters();
            var table = BalanceTable.Play(files.Select(LoadFighter).ToArray(), files.Select(LoadMind).ToArray(), ReadMatches());
            Directory.CreateDirectory(Path.GetDirectoryName(Result));
            File.WriteAllText(Result, table.Write());
            Debug.Log($"{Result}\n{table.Write()}");
        }

        private static int ReadMatches()
        {
            var arguments = Environment.GetCommandLineArgs();
            var place = Array.IndexOf(arguments, MatchesArgument);
            return place < 0 ? UsualMatches : int.Parse(arguments[place + 1]);
        }
    }
}
