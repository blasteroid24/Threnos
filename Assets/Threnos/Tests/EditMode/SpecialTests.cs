using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    public sealed class SpecialTests
    {
        private Fight _fight;

        [SetUp]
        public void SetUp()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json");
            _fight = Fight.Practice(FighterFile.Parse(file.text));
            for (var i = 0; i < 12; i++) _fight.Tick(new FighterInput(FighterButtons.Forward, FighterButtons.None));
        }

        [TestCase("needle-step", 25)]
        [TestCase("resonance", 50)]
        [TestCase("last-chord", 100)]
        public void Special_SpendsItsPower_AsItStarts(string id, int cost)
        {
            _fight.FillPower();
            Start(id);

            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Attack));
            Assert.That(_fight.Fighter.Power, Is.EqualTo(100 - cost));
        }

        [Test]
        public void Special_IsRefused_WithoutEnoughPower()
        {
            Press(FighterButtons.Special);

            Assert.That(_fight.Events.Single().Kind, Is.EqualTo(CombatEventKind.SpecialRefused));
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Idle));
            Wait(60);
            Assert.That(_fight.Opponent.TotalDamage, Is.Zero);
        }

        [Test]
        public void Marks_AddUp_StopAtFive_AndFadeAfterSixSeconds()
        {
            LandPalm();
            Assert.That(_fight.Opponent.Marks, Is.EqualTo(2));
            LandPalm();
            LandPalm();
            Assert.That(_fight.Opponent.Marks, Is.EqualTo(5));

            Press(FighterButtons.Forward | FighterButtons.Palm);
            Wait(15);
            Wait(_fight.HitStop + 359);
            Assert.That(_fight.Opponent.Marks, Is.EqualTo(5));
            Wait(1);
            Assert.That(_fight.Opponent.Marks, Is.Zero);
        }

        [Test]
        public void NeedleStep_HitsOnFrame17_AndEndsBehindTheDummy()
        {
            _fight.FillPower();
            Assert.That(_fight.Fighter.Position.X, Is.Negative);
            Start("needle-step");
            var (damage, marks) = (_fight.Opponent.TotalDamage, _fight.Opponent.Marks);
            Wait(15);
            Assert.That(_fight.Opponent.TotalDamage, Is.EqualTo(damage));
            Wait(1);

            Assert.That(_fight.Opponent.TotalDamage, Is.EqualTo(damage + 12));
            Assert.That(_fight.Opponent.Marks, Is.EqualTo(marks + 2));
            Assert.That(_fight.Fighter.Position.X, Is.Positive);
        }

        // Within reach the jab of its row leaves a mark too.
        [TestCase(0, false, 10)]
        [TestCase(0, true, 19)]
        [TestCase(1, true, 37)]
        [TestCase(3, true, 55)]
        public void Resonance_DealsTenPlusNinePerMark(int palms, bool withinReach, int expected)
        {
            for (var i = 0; i < 30 && !withinReach; i++)
                _fight.Tick(new FighterInput(FighterButtons.Back, FighterButtons.None));
            for (var i = 0; i < palms; i++) LandPalm();
            _fight.FillPower();
            Start("resonance");
            var before = _fight.Opponent.TotalDamage;
            Wait(80);

            Assert.That(_fight.Opponent.TotalDamage - before, Is.EqualTo(expected));
            Assert.That(_fight.Opponent.Marks, Is.Zero);
        }

        [Test]
        public void Resonance_BurstsOneMarkEveryThreeTicks_BesidesTheFreezeOfEach()
        {
            LandPalm();
            _fight.FillPower();
            Start("resonance");
            Wait(22);
            Assert.That(_fight.Events.Single().Kind, Is.EqualTo(CombatEventKind.HitLanded));
            Wait(_fight.HitStop);

            for (var index = 0; index < 3; index++)
            {
                Wait(2);
                Assert.That(_fight.Events, Is.Empty);
                Wait(1);
                Assert.That(_fight.Events.Single().Kind, Is.EqualTo(CombatEventKind.MarkBurst));
                Assert.That(_fight.Events.Single().Index, Is.EqualTo(index));
                Assert.That(_fight.HitStop, Is.EqualTo(Fight.MarkBurstHitStop + index));
                Wait(_fight.HitStop);
            }
        }

        [Test]
        public void LastChord_PlaysFiveStrikesThenSilenceThenTheBurst()
        {
            LandPalm();
            _fight.FillPower();
            var before = _fight.Opponent.TotalDamage;
            Press(FighterButtons.Special);
            Wait(12);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Finisher));
            Assert.That(_fight.Opponent.TotalDamage, Is.EqualTo(before));
            Wait(_fight.HitStop);

            var finisher = _fight.Fighter.Data.Finisher;
            Wait(finisher.LastStrike);
            Assert.That(_fight.Opponent.TotalDamage - before, Is.EqualTo(30));
            Wait(59);
            Assert.That(_fight.Opponent.TotalDamage - before, Is.EqualTo(30), "The silence must be a full second.");
            Wait(1);
            Assert.That(_fight.Opponent.TotalDamage - before, Is.EqualTo(60));
            Assert.That(_fight.Opponent.Marks, Is.Zero);

            Assert.That(_fight.HitStop, Is.EqualTo(Fight.FinisherHitStop));
            Wait(_fight.HitStop);
            Wait(finisher.Ending);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Finisher));
            Wait(1);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Idle));
        }

        [Test]
        public void LastChord_ThatMisses_StillSpendsItsPower()
        {
            for (var i = 0; i < 60; i++) _fight.Tick(new FighterInput(FighterButtons.Back, FighterButtons.None));
            _fight.FillPower();
            Press(FighterButtons.Special);
            Assert.That(_fight.Fighter.Power, Is.Zero);
            Wait(80);

            Assert.That(_fight.Fighter.Power, Is.EqualTo(2), "Only what 80 ticks charge.");
            Assert.That(_fight.Opponent.TotalDamage, Is.Zero);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Idle));
        }

        [TestCase(12, true)]
        [TestCase(70, false)]
        public void NormalMove_CancelsIntoASpecial_OnlyIfItHit(int stepsIn, bool expected)
        {
            // Positive walks in from here; the miss case walks out of range instead.
            var direction = expected ? FighterButtons.Forward : FighterButtons.Back;
            for (var i = 0; i < stepsIn; i++) _fight.Tick(new FighterInput(direction, FighterButtons.None));
            _fight.FillPower();
            Press(FighterButtons.Heavy);
            Wait(21);
            Wait(_fight.HitStop);
            while (_fight.Fighter.Action == FighterAction.Attack && _fight.Fighter.Frame < 22) Wait(1);
            Enter("needle-step");

            // The jab of the row may follow the kick too, so the special comes on the kick's own time or right after the jab.
            var kick = _fight.Fighter.Data.FindMove("spinning-back-kick");
            var started = false;
            for (var i = 0; i < kick.Frames.Total - 22 - 4; i++)
            {
                started |= _fight.Fighter.Move?.Id == "needle-step";
                Wait(1);
            }

            Assert.That(started, Is.EqualTo(expected));
        }

        private void LandPalm()
        {
            var before = _fight.Opponent.TotalDamage;
            Press(FighterButtons.Forward | FighterButtons.Palm);
            Wait(60);
            Assert.That(_fight.Opponent.TotalDamage, Is.EqualTo(before + 12));
        }

        /// <summary>Ends on the first tick of the move, which can come after the strikes of its row.</summary>
        private void Start(string id)
        {
            Enter(id);
            for (var i = 0; _fight.Fighter.Move?.Id != id; i++)
            {
                Assert.That(i, Is.LessThan(60), $"{id} never started.");
                Wait(1);
            }
        }

        private void Enter(string id)
        {
            var move = _fight.Fighter.Data.FindMove(id);
            if (move.Command.Count == 0) Press(move.Button);
            for (var i = 0; i < move.Command.Count; i++) Press(move.Command[i]);
        }

        private void Press(FighterButtons button) => _fight.Tick(new FighterInput(button, button));

        private void Wait(int ticks)
        {
            for (var i = 0; i < ticks; i++) _fight.Tick(default);
        }
    }
}
