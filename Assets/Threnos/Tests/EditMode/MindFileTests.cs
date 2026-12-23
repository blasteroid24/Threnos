using System;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    public sealed class MindFileTests
    {
        private static string File =>
            AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/opponent-medium.json").text;

        [Test]
        public void Parse_ReadsTheMediumOpponent()
        {
            var mind = MindFile.Parse(File);
            Assert.That(mind.Name, Is.EqualTo("Echo"));
            Assert.That(mind.Attacks.Any(a => a.Presses[0] == (FighterButtons.Down | FighterButtons.Heavy)), Is.True);
        }

        [Test]
        public void MediumOpponent_NeverReactsFasterThanAPerson() =>
            Assert.That(MindFile.Parse(File).Reaction, Is.GreaterThanOrEqualTo(15), "15 ticks are a quarter second.");

        [Test]
        public void Parse_RejectsAnUnknownButton() =>
            Assert.Throws<FormatException>(() => MindFile.Parse(File.Replace("Down+Heavy", "Down+Haevy")));

        [Test]
        public void Parse_RejectsAnAttackWithoutAnAttackButton() =>
            Assert.Throws<ArgumentException>(() => MindFile.Parse(File.Replace("Down+Heavy", "Down")));

        [Test]
        public void Parse_RejectsChancesOverOneHundred() =>
            Assert.Throws<ArgumentException>(
                () => MindFile.Parse(File.Replace("\"dodgeChance\": 12", "\"dodgeChance\": 90")));

        [Test]
        public void Parse_RejectsAnEmptyFile() => Assert.Throws<FormatException>(() => MindFile.Parse("{}"));
    }
}
