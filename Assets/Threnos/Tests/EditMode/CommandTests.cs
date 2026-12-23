using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>The rows of presses that start Needle Step and Resonance.</summary>
    public sealed class CommandTests
    {
        private const FighterButtons Forward = FighterButtons.Forward;
        private const FighterButtons Back = FighterButtons.Back;
        private const FighterButtons Down = FighterButtons.Down;
        private const FighterButtons Light = FighterButtons.Light;
        private const FighterButtons Heavy = FighterButtons.Heavy;

        private Fight _fight;

        [SetUp]
        public void SetUp()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json");
            _fight = Fight.Practice(FighterFile.Parse(file.text));
            _fight.FillPower();
        }

        // Thumbs are fast or slow, and the row has to work beside the dummy and far away, where its jab misses.
        [Test]
        public void Row_StartsItsSpecial_AtAnyPaceUpToTheLongestGap(
            [Values("needle-step", "resonance")] string id, [Values(1, 2, 5, 10, 15, 20)] int gap, [Values] bool withinReach)
        {
            if (withinReach) Hold(Forward, 12);
            Hold(FighterButtons.None, 1);
            Enter(gap, _fight.Fighter.Data.FindMove(id).Command.ToArray());
            Assert.That(Started(id, 40), Is.True);
        }

        [TestCase("a pause that is too long", 21, Forward, Light, Forward, Light)]
        [TestCase("only half of it", 5, Forward, Light)]
        [TestCase("the wrong last button", 5, Forward, Light, Forward, Heavy)]
        [TestCase("the wrong direction", 5, Forward, Light, Back, Light)]
        [TestCase("another strike in between", 5, Forward, Light, Heavy, Forward, Light)]
        [TestCase("no second direction", 5, Forward, Light, Light)]
        public void Row_WithAMistake_StartsNoSpecial(string mistake, int gap, params FighterButtons[] row)
        {
            Enter(gap, row);
            Assert.That(Started(null, 60), Is.False, mistake);
        }

        /// <summary>Otherwise walking in with a combo would spend power that nobody wanted to spend.</summary>
        [Test]
        public void HoldingTheDirectionThroughTheRow_IsAPlainCombo()
        {
            Hold(Forward, 12);
            for (var i = 0; i < 60; i++)
            {
                _fight.Tick(new FighterInput(Forward | Light, i % 8 == 0 ? Light : FighterButtons.None));
                Assert.That(_fight.Fighter.Move == null || !_fight.Fighter.Move.IsSpecial, Is.True);
            }
        }

        [Test]
        public void WalkingIn_CountsAsTheFirstDirection_HoweverLongItTook()
        {
            Hold(Forward, 60);
            _fight.Tick(new FighterInput(Forward | Light, Light));
            Hold(FighterButtons.None, 5);
            Enter(5, Forward, Light);
            Assert.That(Started("needle-step", 40), Is.True);
        }

        /// <summary>A stick never reports a press, only where it is held.</summary>
        [Test]
        public void Directions_ThatAreOnlyHeld_CountToo()
        {
            for (var i = 0; i < 2; i++)
            {
                Hold(Down, 4);
                _fight.Tick(new FighterInput(Down | Light, Light));
                Hold(FighterButtons.None, 4);
            }

            Assert.That(Started("resonance", 40), Is.True);
        }

        [Test]
        public void WithoutEnoughPower_ItIsRefused_AndTheLastPressIsStillAStrike()
        {
            _fight.Reset();
            Hold(Forward, 12);
            Hold(FighterButtons.None, 1);
            Enter(4, Forward, Light, Forward, Light);
            var refused = 0;
            for (var i = 0; i < 20 && _fight.Fighter.Move?.Id != "cross"; i++)
            {
                Hold(FighterButtons.None, 1);
                refused += _fight.Events.Count(e => e.Kind == CombatEventKind.SpecialRefused);
            }

            Assert.That(_fight.Fighter.Move?.Id, Is.EqualTo("cross"));
            Assert.That(refused, Is.EqualTo(1));
        }

        [Test]
        public void TheRow_IsForgotten_WhenTheFightStartsOver()
        {
            Enter(3, Forward, Light);
            _fight.Reset();
            _fight.FillPower();
            Enter(3, Forward, Light);
            Assert.That(Started(null, 60), Is.False);
        }

        /// <param name="id">Null for any special.</param>
        private bool Started(string id, int ticks)
        {
            for (var i = 0; i < ticks; i++)
            {
                var move = _fight.Fighter.Move;
                if (move != null && (id == null ? move.IsSpecial : move.Id == id)) return true;
                Hold(FighterButtons.None, 1);
            }

            return false;
        }

        /// <summary>Each press lasts one tick. The gap is from one press to the next.</summary>
        private void Enter(int gap, params FighterButtons[] row)
        {
            for (var i = 0; i < row.Length; i++)
            {
                if (i > 0) Hold(FighterButtons.None, gap - 1);
                _fight.Tick(new FighterInput(row[i], row[i]));
            }
        }

        private void Hold(FighterButtons buttons, int ticks)
        {
            for (var i = 0; i < ticks; i++) _fight.Tick(new FighterInput(buttons, FighterButtons.None));
        }
    }
}
