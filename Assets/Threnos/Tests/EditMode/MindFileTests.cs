using System;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using Regex = System.Text.RegularExpressions.Regex;

namespace Threnos.Tests
{
    /// <summary>One file says how good the computer opponent is, and one for each fighter what it likes to do.</summary>
    public sealed class MindFileTests
    {
        private static string Medium => SixFighters.Text("opponent-medium");
        private static string Marrow => SixFighters.Text("Habits/marrow-quill");
        private static string Bako => SixFighters.Text("Habits/bako-thorne");

        [Test]
        public void Parse_ReadsTheMediumOpponent()
        {
            var mind = MindFile.Parse(Medium, Marrow);
            Assert.That((mind.RecognizeAfter, mind.RecognizeChance), Is.EqualTo((2, 50)));
            Assert.That(mind.Habits.Fighter, Is.EqualTo("marrow-quill"));
            Assert.That(
                mind.Habits.Attacks.Any(attack => attack.Move == null && attack.Presses[0] == (FighterButtons.Down | FighterButtons.Heavy)),
                Is.True);
        }

        [Test]
        public void ParseHabits_ReadsWhenAMoveIsTried()
        {
            var habits = MindFile.ParseHabits(Bako);
            var rocks = habits.Attacks.Single(attack => attack.Move == "two-stones");
            Assert.That(rocks.Nearest, Is.GreaterThan(1500), "Rocks are for whoever stays away.");
            Assert.That(rocks.WeightOnGuard, Is.EqualTo(rocks.Weight), "The file says nothing about a guard, so it changes nothing.");
            var slam = habits.Attacks.Single(attack => attack.Move == "slam");
            Assert.That(slam.WeightOnGuard, Is.GreaterThan(slam.Weight));
            Assert.That(habits.AfterHit.Select(habit => habit.Move), Contains.Item("last-arch"));
        }

        [Test]
        public void MediumOpponent_NeverReactsFasterThanAPerson() =>
            Assert.That(MindFile.Parse(Medium, Marrow).Reaction, Is.GreaterThanOrEqualTo(15), "15 ticks are a quarter second.");

        [Test]
        public void Parse_RejectsAnUnknownButton() =>
            Assert.Throws<FormatException>(() => MindFile.ParseHabits(Marrow.Replace("Down+Heavy", "Down+Haevy")));

        [Test]
        public void Parse_RejectsAnAttackWithoutAnAttackButton() =>
            Assert.Throws<ArgumentException>(() => MindFile.ParseHabits(Marrow.Replace("Down+Heavy", "Down")));

        [Test]
        public void Parse_RejectsChancesOverOneHundred()
        {
            Assert.Throws<ArgumentException>(() => MindFile.Parse(Medium.Replace("\"dodgeChance\": 7", "\"dodgeChance\": 90"), Marrow));
            Assert.Throws<ArgumentOutOfRangeException>(() => MindFile.ParseHabits(Regex.Replace(Marrow, "\"chance\": \\d+", "\"chance\": 101")));
        }

        [Test]
        public void EveryFighter_HasHabitsOfTheirOwn_ThatNameOnlyTheirMoves()
        {
            foreach (var fighter in SixFighters.Load())
            {
                var mind = SixFighters.LoadMind(fighter.Id);
                Assert.That(mind.Habits.Fighter, Is.EqualTo(fighter.Id));
                Assert.DoesNotThrow(() => _ = new Match(fighter, fighter, new OpponentMind(mind, 1)), fighter.Id);
            }
        }

        /// <summary>Otherwise the opponent would quietly never do it.</summary>
        [Test]
        public void HabitsOfSomebodyElse_AreRefused()
        {
            var tamsin = SixFighters.Load("tamsin-rook");
            var mind = new OpponentMind(SixFighters.LoadMind("bako-thorne"), 1);
            Assert.That(
                () => new Match(tamsin, tamsin, mind),
                Throws.ArgumentException.With.Message.Contains("bako-thorne").And.Message.Contains("tamsin-rook"));
        }

        [Test]
        public void Parse_RejectsAnEmptyFile() => Assert.Throws<FormatException>(() => MindFile.ParseHabits("{}"));
    }
}
