using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Forward or back flicked twice is a dash, and a dash can also follow a strike that hit.</summary>
    public sealed class DashTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const FighterButtons Forward = FighterButtons.Forward;
        private const FighterButtons Back = FighterButtons.Back;
        private const FighterButtons Down = FighterButtons.Down;
        private const FighterButtons Light = FighterButtons.Light;
        private const FighterButtons Heavy = FighterButtons.Heavy;
        private const int Close = 900;

        private MovementData _movement;
        private Fight _fight;

        [SetUp]
        public void SetUp()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json");
            var marrow = FighterFile.Parse(file.text);
            _movement = marrow.Movement;
            _fight = Fight.Duel(marrow, marrow);
        }

        [TestCase(Forward, FighterAction.DashForward)]
        [TestCase(Back, FighterAction.DashBack)]
        public void TwoFlicks_StartADash_OnTheTickOfTheSecond(FighterButtons way, FighterAction dash)
        {
            Hold(way);
            Hold(None);
            Assert.That(_fight.Fighter.Action, Is.Not.EqualTo(dash));
            Hold(way);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(dash));
            Assert.That(_fight.Fighter.Frame, Is.EqualTo(1));
        }

        [Test]
        public void ADashForward_CoversItsWayInItsTicks()
        {
            Flick(Forward, stopBeforeLast: true);
            var before = _fight.Distance;
            Hold(Forward);
            for (var tick = 1; tick < _movement.DashForwardTicks; tick++)
            {
                Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.DashForward));
                Hold(None);
            }

            Assert.That(before - _fight.Distance, Is.EqualTo(_movement.DashForwardTicks * _movement.DashForwardPerTick).Within(2));
            Hold(None);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Idle));
        }

        [Test]
        public void ADashBack_CoversItsWayInItsTicks()
        {
            WalkIn();
            Flick(Back, stopBeforeLast: true);
            var before = _fight.Distance;
            Hold(Back);
            for (var tick = 1; tick < _movement.DashBackTicks; tick++) Hold(None);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.DashBack));
            Assert.That(_fight.Distance - before, Is.EqualTo(_movement.DashBackTicks * _movement.DashBackPerTick).Within(2));
        }

        [Test]
        public void ADash_NeverGoesIntoTheOpponent()
        {
            WalkIn();
            Flick(Forward);
            for (var tick = 0; tick < _movement.DashForwardTicks; tick++) Hold(None);
            Assert.That(_fight.Distance, Is.EqualTo(2 * _movement.BodyRadius).Within(2));
        }

        [TestCase(15, true)]
        [TestCase(16, false)]
        public void TheTwoFlicks_MayLieFifteenTicksApart(int apart, bool dashes)
        {
            Hold(Back);
            for (var tick = 1; tick < apart; tick++) Hold(None);
            Hold(Back);
            Assert.That(_fight.Fighter.Action == FighterAction.DashBack, Is.EqualTo(dashes));
        }

        [Test]
        public void HoldingADirection_IsNoDash()
        {
            for (var tick = 0; tick < 60; tick++)
            {
                Hold(Back);
                Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.WalkBack));
            }
        }

        [TestCase(Forward, Back, Forward)]
        [TestCase(Forward, Back, Back | Forward)]
        [TestCase(Down | Forward, Down, Down | Forward)]
        public void OtherWaysOfMovingTheStick_AreNoDash(FighterButtons first, FighterButtons second, FighterButtons third)
        {
            Hold(first);
            Hold(second);
            Hold(third);
            for (var tick = 0; tick < 3; tick++)
            {
                Hold(None);
                Assert.That(_fight.Fighter.Action, Is.Not.EqualTo(FighterAction.DashForward).And.Not.EqualTo(FighterAction.DashBack));
            }
        }

        /// <summary>The row of Needle Step has two forwards too.</summary>
        [Test]
        public void AnAttackBetweenTheFlicks_MakesItNoDash()
        {
            _fight.FillPower();
            var specials = 0;
            for (var tick = 0; tick < 60; tick++)
            {
                var press = tick switch { 0 => Forward, 4 => Light, 8 => Forward, 12 => Light, _ => None };
                Press(press);
                Assert.That(_fight.Fighter.Action, Is.Not.EqualTo(FighterAction.DashForward));
                if (_fight.Fighter.Move?.Id == "needle-step" && _fight.Fighter.Frame == 1) specials++;
            }

            Assert.That(specials, Is.EqualTo(1));
        }

        /// <summary>Walking in, a jab, a dash and another jab hold the same presses as Needle Step, and nobody means that.</summary>
        [Test]
        public void ADash_DoesNotFinishTheRowOfASpecial()
        {
            _fight.FillPower();
            Assert.That(Specials(Forward, Light, Forward, Forward, Light), Is.Zero);
        }

        [Test]
        public void ADash_CountsAsTheFirstDirectionOfARow()
        {
            _fight.FillPower();
            Assert.That(Specials(Forward, Forward, Light, Forward, Light), Is.EqualTo(1));
        }

        private int Specials(params FighterButtons[] row)
        {
            const int gap = 6;
            var specials = 0;
            for (var tick = 0; tick < 90; tick++)
            {
                Press(tick % gap == 0 && tick / gap < row.Length ? row[tick / gap] : None);
                if (_fight.Fighter.Move?.IsSpecial == true && _fight.Fighter.Frame == 1) specials++;
            }

            return specials;
        }

        [Test]
        public void AStrikePressedWithTheSecondFlick_Wins()
        {
            Hold(Forward);
            Hold(None);
            _fight.Tick(new FighterInput(Forward | Heavy, Heavy), default);
            Assert.That(_fight.Fighter.Move.Id, Is.EqualTo("knee"));
        }

        [Test]
        public void AStrikePressedInADash_ComesOutRightAfterIt()
        {
            Flick(Forward);
            Press(Light);
            for (var tick = 2; tick < _movement.DashForwardTicks; tick++) Hold(None);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.DashForward));
            Hold(None);
            Assert.That(_fight.Fighter.Move?.Id, Is.EqualTo("jab"));
        }

        [TestCase(Forward, FighterAction.DashForward)]
        [TestCase(Back, FighterAction.DashBack)]
        public void AStrikeThatHit_CanBeLeftWithADash_RightAfterTheFreeze(FighterButtons way, FighterAction dash)
        {
            WalkIn();
            Press(Heavy);
            while (_fight.HitStop == 0) Hold(None);
            Flick(way);
            while (_fight.HitStop > 0) Hold(None);
            Hold(None);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(dash));
            Assert.That(_fight.Opponent.Action, Is.EqualTo(FighterAction.HitStun));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AStrikeThatMissedOrWasBlocked_CannotBeLeftWithADash(bool blocked)
        {
            if (blocked) WalkIn();
            var guard = new FighterInput(blocked ? Back : None, None);
            _fight.Tick(new FighterInput(Heavy, Heavy), guard);
            var move = _fight.Fighter.Move;
            while (_fight.Fighter.Frame < move.Frames.FirstActiveFrame) _fight.Tick(default, guard);
            Flick(Back);
            while (_fight.Fighter.Action == FighterAction.Attack) Hold(None);
            Assert.That(_fight.Fighter.HasHit, Is.False);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.DashBack), "It should wait until the strike is over.");
        }

        [Test]
        public void ACombo_GoesOnWithADashForwardOnlyOnce()
        {
            WalkIn();
            Assert.That(HitThenFlick(Heavy, Forward), Is.EqualTo(FighterAction.DashForward));
            while (_fight.Fighter.Action == FighterAction.DashForward) Hold(None);
            Assert.That(HitThenFlick(Light, Forward), Is.EqualTo(FighterAction.Attack));
        }

        [Test]
        public void ADashBack_EndsAnyCombo()
        {
            WalkIn();
            Assert.That(HitThenFlick(Heavy, Forward), Is.EqualTo(FighterAction.DashForward));
            while (_fight.Fighter.Action == FighterAction.DashForward) Hold(None);
            Assert.That(HitThenFlick(Light, Back), Is.EqualTo(FighterAction.DashBack));
        }

        [Test]
        public void ADash_DoesNotGuard()
        {
            WalkIn();
            _fight.Tick(new FighterInput(Back, None), new FighterInput(Heavy, Heavy));
            while (_fight.Opponent.Frame < 12) Hold(None);
            Flick(Forward);
            while (_fight.HitStop == 0) Hold(None);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.HitStun));
        }

        [Test]
        public void ADirectionHeldThroughAHit_IsNotAFlick()
        {
            WalkIn();
            _fight.Tick(new FighterInput(Forward, None), new FighterInput(Light, Light));
            while (_fight.Fighter.Action != FighterAction.HitStun) Hold(Forward);
            while (_fight.HitStop > 0) Hold(Forward);
            Hold(None);
            Hold(Forward);
            while (_fight.Fighter.Action == FighterAction.HitStun) Hold(None);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Idle));
        }

        /// <returns>What the fighter does on the first tick after the freeze.</returns>
        private FighterAction HitThenFlick(FighterButtons strike, FighterButtons way)
        {
            Press(strike);
            for (var tick = 0; _fight.HitStop == 0; tick++)
            {
                Assert.That(tick, Is.LessThan(60), "It never hit.");
                Hold(None);
            }

            Assert.That(_fight.Opponent.Action, Is.EqualTo(FighterAction.HitStun));
            Flick(way);
            while (_fight.HitStop > 0) Hold(None);
            Hold(None);
            return _fight.Fighter.Action;
        }

        private void WalkIn()
        {
            while (_fight.Distance > Close) Hold(Forward);
            for (var tick = 0; tick < 20; tick++) Hold(None);
        }

        private void Flick(FighterButtons way, bool stopBeforeLast = false)
        {
            Hold(way);
            Hold(None);
            if (!stopBeforeLast) Hold(way);
        }

        private void Hold(FighterButtons buttons) => _fight.Tick(new FighterInput(buttons, None), default);

        private void Press(FighterButtons buttons) =>
            _fight.Tick(new FighterInput(buttons, buttons & FighterButtons.Attacks), default);
    }
}
