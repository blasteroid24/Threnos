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
            Assert.That((mind.RecognizeAfter, mind.RecognizeChance), Is.EqualTo((2, 50)));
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
                () => MindFile.Parse(File.Replace("\"dodgeChance\": 7", "\"dodgeChance\": 90")));

        [Test]
        public void EverySpecial_IsOneThatMarrowHas()
        {
            var marrow = FighterFile.Parse(
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json").text);
            var specials = MindFile.Parse(File).Attacks.Where(attack => attack.Special != null).ToList();
            Assert.That(specials, Is.Not.Empty);
            foreach (var attack in specials) Assert.That(marrow.FindMove(attack.Special), Is.Not.Null, attack.Special);
        }

        [Test]
        public void Parse_RejectsAnEmptyFile() => Assert.Throws<FormatException>(() => MindFile.Parse("{}"));
    }
}
