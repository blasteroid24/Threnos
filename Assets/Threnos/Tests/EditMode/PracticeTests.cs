using System.Collections.Generic;
using System.Linq;
using Threnos.Combat;
using Threnos.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    public sealed class PracticeTests
    {
        private const string FighterPath = "Assets/Threnos/Data/marrow-quill.json";

        private const int StepsIn = 12;

        private static readonly FighterInput Nothing = default;

        private Fight _fight;

        [SetUp]
        public void SetUp() => _fight = Fight.Practice(LoadMarrow());

        [TestCase(FighterButtons.Light, FighterButtons.None, "jab", 8, 5, 4)]
        [TestCase(FighterButtons.Heavy, FighterButtons.None, "spinning-back-kick", 19, 20, 12)]
        [TestCase(FighterButtons.Heavy, FighterButtons.Down, "low-kick", 13, 9, 6)]
        [TestCase(FighterButtons.Heavy, FighterButtons.Forward, "knee", 15, 14, 9)]
        [TestCase(FighterButtons.Palm, FighterButtons.None, "palm", 16, 12, 10)]
        public void StarterMove_HitsOnItsExactFrame(
            FighterButtons button, FighterButtons held, string move, int hitTick, int damage, int power)
        {
            WalkIntoRange();

            _fight.Tick(new FighterInput(held | button, button));
            Assert.That(_fight.Fighter.Move.Id, Is.EqualTo(move), "The press must start the move on the same tick.");
            Wait(hitTick - 2);
            Assert.That(_fight.Opponent.TotalDamage, Is.Zero, "It hit early.");

            Wait(1);
            Assert.That(_fight.Opponent.TotalDamage, Is.EqualTo(damage));
            Assert.That(_fight.Fighter.Power, Is.EqualTo(power + ChargeAfter(StepsIn + hitTick)));
            Assert.That(_fight.Events.Single(e => e.Kind == CombatEventKind.HitLanded).Frame, Is.EqualTo(hitTick));
        }

        [Test]
        public void Move_HitsOnlyOnce()
        {
            WalkIntoRange();
            Press(FighterButtons.Heavy);
            Wait(120);

            Assert.That(_fight.Opponent.TotalDamage, Is.EqualTo(20));
        }

        [Test]
        public void Move_OutOfReach_DoesNothing()
        {
            _fight.Tick(new FighterInput(FighterButtons.Back, FighterButtons.None));
            Hold(FighterButtons.Back, 60);
            Press(FighterButtons.Light);
            Wait(60);

            Assert.That(_fight.Opponent.TotalDamage, Is.Zero);
            Assert.That(_fight.Fighter.Power, Is.EqualTo(ChargeAfter(122)), "A miss must give nothing extra.");
        }

        [Test]
        public void Power_GrowsByTwoEverySecond_AndStopsWhenFull()
        {
            Wait(29);
            Assert.That(_fight.Fighter.Power, Is.Zero);
            Wait(1);
            Assert.That(_fight.Fighter.Power, Is.EqualTo(1));
            Wait(30);
            Assert.That(_fight.Fighter.Power, Is.EqualTo(2));

            Wait(48 * 60);
            Assert.That(_fight.Fighter.Power, Is.EqualTo(98));
            Wait(5 * 60);
            Assert.That(_fight.Fighter.Power, Is.EqualTo(100));
        }

        [Test]
        public void LightThreeTimes_ChainsJabCrossElbow()
        {
            WalkIntoRange();

            var hits = Play((0, FighterButtons.Light), (10, FighterButtons.Light), (25, FighterButtons.Light));

            Assert.That(hits, Is.EqualTo(new[] { "jab", "cross", "elbow" }));
            Assert.That(_fight.Opponent.TotalDamage, Is.EqualTo(24));
        }

        [Test]
        public void MixedCombo_ChainsPunchesIntoTheKickOrThePalm()
        {
            WalkIntoRange();
            var kick = Play((0, FighterButtons.Light), (10, FighterButtons.Light), (25, FighterButtons.Heavy));
            Assert.That(kick, Is.EqualTo(new[] { "jab", "cross", "spinning-back-kick" }));

            _fight.Reset();
            WalkIntoRange();
            var palm = Play(
                (0, FighterButtons.Light), (10, FighterButtons.Heavy | FighterButtons.Down), (32, FighterButtons.Palm));
            Assert.That(palm, Is.EqualTo(new[] { "jab", "low-kick", "palm" }));
        }

        [Test]
        public void Combo_CountsLinkedHits_AndEndsAfterAGap()
        {
            WalkIntoRange();
            Press(FighterButtons.Light);
            Wait(7);
            Press(FighterButtons.Light);
            while (_fight.Opponent.ComboHits < 2) Wait(1);
            Assert.That(_fight.Opponent.ComboDamage, Is.EqualTo(13));

            Wait(_fight.HitStop + FighterState.DummyComboGapTicks);
            Assert.That(_fight.Opponent.ComboHits, Is.EqualTo(2));
            Wait(1);
            Assert.That(_fight.Opponent.ComboHits, Is.Zero);
        }

        [Test]
        public void DummyHealth_FallsWithEachHit_AndStaysDown_WhileSomeIsLeft()
        {
            WalkIntoRange();
            Press(FighterButtons.Heavy);
            Wait(120);
            Assert.That(_fight.Opponent.Health, Is.EqualTo(_fight.Opponent.Data.Health - 20));

            _fight.Reset();
            Assert.That(_fight.Opponent.Health, Is.EqualTo(_fight.Opponent.Data.Health));
        }

        [Test]
        public void DummyHealth_StopsAtZero_AndFillsUpWhenTheComboEnds()
        {
            WalkIntoRange();
            for (var kick = 0; kick < 9; kick++)
            {
                Press(FighterButtons.Heavy);
                Wait(120);
            }

            Assert.That(_fight.Opponent.Health, Is.EqualTo(20));
            Press(FighterButtons.Heavy);
            while (_fight.Opponent.ComboHits == 0) Wait(1);
            Assert.That(_fight.Opponent.Health, Is.Zero);

            Wait(_fight.HitStop + FighterState.DummyComboGapTicks);
            Assert.That(_fight.Opponent.Health, Is.Zero);
            Wait(1);
            Assert.That(_fight.Opponent.Health, Is.EqualTo(_fight.Opponent.Data.Health));
        }

        // An unchained sidestep takes 18 ticks, so tick 19 is the first one a buffered press can use.
        [TestCase(8, true)]
        [TestCase(9, false)]
        public void EarlyPress_CountsForEightTicks(int ticksEarly, bool counts)
        {
            Press(FighterButtons.SidestepLeft);
            Wait(18 - ticksEarly - 1);
            Assert.That(_fight.Fighter.Frame, Is.EqualTo(18 - ticksEarly));

            Press(FighterButtons.Light);
            Wait(ticksEarly - 1);

            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Sidestep));
            Wait(1);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(counts ? FighterAction.Attack : FighterAction.Idle));
        }

        [Test]
        public void HitStop_FreezesTheMove()
        {
            WalkIntoRange();
            Press(FighterButtons.Heavy);
            Wait(18);
            Assert.That(_fight.HitStop, Is.EqualTo(10));

            Wait(10);
            Assert.That(_fight.Fighter.Frame, Is.EqualTo(19));
            Wait(1);
            Assert.That(_fight.Fighter.Frame, Is.EqualTo(20));
        }

        [Test]
        public void Dummy_NeverMoves_AndFighterNeverEntersIt()
        {
            var start = _fight.Opponent.Position;
            Hold(FighterButtons.Forward, 200);
            Press(FighterButtons.Heavy);
            Wait(60);

            Assert.That(_fight.Opponent.Position, Is.EqualTo(start));
            Assert.That(_fight.Distance, Is.EqualTo(580));
        }

        [TestCase(FighterButtons.SidestepLeft, 1)]
        [TestCase(FighterButtons.SidestepRight, -1)]
        public void Sidestep_KeepsTheDistance_AndChangesTheAngle(FighterButtons button, int side)
        {
            var before = _fight.Fighter.Position;
            Press(button);
            Assert.That(_fight.Fighter.SidestepsLeft, Is.EqualTo(button == FighterButtons.SidestepLeft));
            Wait(18);

            Assert.That(_fight.Distance, Is.EqualTo(Fight.StartDistance).Within(2));
            Assert.That(before.DistanceTo(_fight.Fighter.Position), Is.GreaterThan(700));
            Assert.That(System.Math.Sign(_fight.Fighter.Position.Z), Is.EqualTo(side));
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Idle));
        }

        [Test]
        public void Guard_StopsWalking()
        {
            Hold(FighterButtons.Guard | FighterButtons.Forward, 10);

            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Guard));
            Assert.That(_fight.Distance, Is.EqualTo(Fight.StartDistance));
        }

        [Test]
        public void PowerAndHealth_StayWithinTheirLimits()
        {
            _fight.FillPower();
            _fight.FillPower();
            Assert.That(_fight.Fighter.Power, Is.EqualTo(100));

            _fight.HurtFighter(20);
            Assert.That(_fight.Fighter.Health, Is.EqualTo(180));
            _fight.HurtFighter(1000);
            Assert.That(_fight.Fighter.Health, Is.Zero);
        }

        [Test]
        public void Reset_RestoresEverything()
        {
            WalkIntoRange();
            Press(FighterButtons.Light);
            Wait(7);
            _fight.HurtFighter(20);
            _fight.Reset();

            Assert.That(_fight.Fighter.Health, Is.EqualTo(200));
            Assert.That(_fight.Fighter.Power, Is.Zero);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Idle));
            Assert.That(_fight.Opponent.TotalDamage, Is.Zero);
            Assert.That(_fight.Opponent.Marks, Is.Zero);
            Assert.That(_fight.HitStop, Is.Zero);
            Assert.That(_fight.Distance, Is.EqualTo(Fight.StartDistance));
        }

        [Test]
        public void SameInputs_GiveTheSameFight()
        {
            var other = Fight.Practice(LoadMarrow());
            var random = new System.Random(9);

            for (var tick = 0; tick < 5000; tick++)
            {
                var input = new FighterInput((FighterButtons)random.Next(4096), (FighterButtons)random.Next(4096));
                if (tick % 200 == 0)
                {
                    _fight.FillPower();
                    other.FillPower();
                }

                _fight.Tick(input);
                other.Tick(input);

                Assert.That(other.Fighter.Position, Is.EqualTo(_fight.Fighter.Position), $"Tick {tick}");
                Assert.That(other.Fighter.Frame, Is.EqualTo(_fight.Fighter.Frame), $"Tick {tick}");
                Assert.That(other.Opponent.TotalDamage, Is.EqualTo(_fight.Opponent.TotalDamage), $"Tick {tick}");
            }

            Assert.That(_fight.Opponent.TotalDamage, Is.Positive, "The test never landed a hit, so it proved little.");
        }

        private static FighterData LoadMarrow() =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(FighterPath).text);

        private void WalkIntoRange() => Hold(FighterButtons.Forward, StepsIn);

        /// <summary>Two a second, in whole points.</summary>
        private static int ChargeAfter(int ticks) => ticks * 2 / 60;

        private void Press(FighterButtons button) => _fight.Tick(new FighterInput(button, button));

        private void Hold(FighterButtons buttons, int ticks)
        {
            for (var i = 0; i < ticks; i++) _fight.Tick(new FighterInput(buttons, FighterButtons.None));
        }

        private void Wait(int ticks)
        {
            for (var i = 0; i < ticks; i++) _fight.Tick(Nothing);
        }

        /// <summary>Presses each button on its tick and returns the moves that hit, in order.</summary>
        private List<string> Play(params (int Tick, FighterButtons Buttons)[] presses)
        {
            var hits = new List<string>();
            for (var tick = 0; tick < 150; tick++)
            {
                var pressed = presses.Where(press => press.Tick == tick).Select(press => press.Buttons).FirstOrDefault();
                Press(pressed);
                hits.AddRange(_fight.Events.Where(e => e.Kind == CombatEventKind.HitLanded).Select(e => e.Move.Id));
            }

            return hits;
        }
    }
}
