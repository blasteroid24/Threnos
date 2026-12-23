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

        [TestCase(FighterButtons.Special1, 25)]
        [TestCase(FighterButtons.Special2, 50)]
        [TestCase(FighterButtons.Special3, 100)]
        public void Special_SpendsItsPower_AsItStarts(FighterButtons button, int cost)
        {
            _fight.FillPower();
            Press(button);

            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Attack));
            Assert.That(_fight.Fighter.Power, Is.EqualTo(100 - cost));
        }

        [TestCase(FighterButtons.Special1)]
        [TestCase(FighterButtons.Special2)]
        [TestCase(FighterButtons.Special3)]
        public void Special_IsRefused_WithoutEnoughPower(FighterButtons button)
        {
            Press(button);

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

            Press(FighterButtons.Palm);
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
            Press(FighterButtons.Special1);
            Wait(15);
            Assert.That(_fight.Opponent.TotalDamage, Is.Zero);
            Wait(1);

            Assert.That(_fight.Opponent.TotalDamage, Is.EqualTo(12));
            Assert.That(_fight.Opponent.Marks, Is.EqualTo(2));
            Assert.That(_fight.Fighter.Position.X, Is.Positive);
        }

        [TestCase(0, 10)]
        [TestCase(1, 28)]
        [TestCase(3, 55)]
        public void Resonance_DealsTenPlusNinePerMark(int palms, int expected)
        {
            for (var i = 0; i < palms; i++) LandPalm();
            _fight.FillPower();
            var before = _fight.Opponent.TotalDamage;
            Press(FighterButtons.Special2);
            Wait(80);

            Assert.That(_fight.Opponent.TotalDamage - before, Is.EqualTo(expected));
            Assert.That(_fight.Opponent.Marks, Is.Zero);
        }

        [Test]
        public void Resonance_BurstsOneMarkEveryThreeTicks()
        {
            LandPalm();
            _fight.FillPower();
            Press(FighterButtons.Special2);
            Wait(22);
            Assert.That(_fight.Events.Single().Kind, Is.EqualTo(CombatEventKind.HitLanded));
            Wait(_fight.HitStop);

            for (var index = 0; index < 2; index++)
            {
                Wait(2);
                Assert.That(_fight.Events, Is.Empty);
                Wait(1);
                Assert.That(_fight.Events.Single().Kind, Is.EqualTo(CombatEventKind.MarkBurst));
                Assert.That(_fight.Events.Single().Index, Is.EqualTo(index));
            }
        }

        [Test]
        public void LastChord_PlaysFiveStrikesThenSilenceThenTheBurst()
        {
            LandPalm();
            _fight.FillPower();
            var before = _fight.Opponent.TotalDamage;
            Press(FighterButtons.Special3);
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
            Press(FighterButtons.Special3);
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
            Press(FighterButtons.Special1);

            Assert.That(_fight.Fighter.Move.Id, Is.EqualTo(expected ? "needle-step" : "spinning-back-kick"));
        }

        private void LandPalm()
        {
            var before = _fight.Opponent.TotalDamage;
            Press(FighterButtons.Palm);
            Wait(60);
            Assert.That(_fight.Opponent.TotalDamage, Is.EqualTo(before + 12));
        }

        private void Press(FighterButtons button) => _fight.Tick(new FighterInput(button, button));

        private void Wait(int ticks)
        {
            for (var i = 0; i < ticks; i++) _fight.Tick(default);
        }
    }
}
