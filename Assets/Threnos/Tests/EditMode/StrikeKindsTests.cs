using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Strikes that hit more than once, that throw the target on the floor, and that come out of a dash.</summary>
    public sealed class StrikeKindsTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const FighterButtons Heavy = FighterButtons.Heavy;
        private const FighterButtons Palm = FighterButtons.Palm;
        private const FighterButtons Sweep = FighterButtons.Down | FighterButtons.Palm;
        private const int Close = 900;

        private FighterData _marrow;
        private Fight _fight;

        [SetUp]
        public void SetUp()
        {
            _marrow = FighterFile.Parse(
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json").text);
            _fight = Fight.Duel(_marrow, _marrow);
        }

        [TestCase(FighterButtons.Palm, "uppercut")]
        [TestCase(FighterButtons.Palm | FighterButtons.Forward, "palm")]
        [TestCase(FighterButtons.Palm | FighterButtons.Down, "leg-sweep")]
        [TestCase(FighterButtons.Heavy, "spinning-back-kick")]
        public void ADirection_PicksTheStrike(FighterButtons press, string expected)
        {
            WalkTo(Close);
            Press(press);
            Assert.That(_fight.Fighter.Move.Id, Is.EqualTo(expected));
        }

        [TestCase("uppercut,rising-elbow,sky-uppercut", Palm, Palm, Palm)]
        [TestCase("spinning-back-kick,hurricane-kick,hurricane-kick,hurricane-kick", Heavy, Heavy)]
        [TestCase("low-kick,tail-kick", FighterButtons.Down | Heavy, Heavy)]
        public void TheSameButtonAgain_GoesOnWithTheNextStrike(string expected, params FighterButtons[] presses)
        {
            WalkTo(Close);
            Assert.That(string.Join(",", Land(presses).Select(hit => hit.Move.Id)), Is.EqualTo(expected));
        }

        [Test]
        public void TheHurricaneKick_HitsThreeTimes_NineFramesApart_AndOnlyTheLastOneThrows()
        {
            WalkTo(Close);
            Press(Heavy);
            Until(() => _fight.HitStop > 0);
            Press(Heavy);
            Until(() => _fight.Fighter.Move.Id == "hurricane-kick");
            var frames = new List<int>();
            var falls = new List<bool>();
            while (_fight.Fighter.Action == FighterAction.Attack)
            {
                if (_fight.Events.Any(e => e.Kind == CombatEventKind.HitLanded))
                {
                    frames.Add(_fight.Fighter.Frame);
                    falls.Add(_fight.Opponent.Action == FighterAction.Down);
                }

                Tick();
            }

            var first = _marrow.FindMove("hurricane-kick").Frames.FirstActiveFrame;
            Assert.That(frames, Is.EqualTo(new[] { first, first + 9, first + 18 }));
            Assert.That(falls, Is.EqualTo(new[] { false, false, true }));
        }

        /// <summary>The victim must not slip out between two of its kicks, not even late in a combo.</summary>
        [Test]
        public void AMoveWithMoreHits_StunsAtLeastUntilItsNextOne()
        {
            foreach (var move in _marrow.Moves.Where(move => move.Hits > 1))
                Assert.That(ComboRules.StunOf(move, hitsBefore: 20, isRepeated: true), Is.GreaterThanOrEqualTo(move.HitGap));
        }

        [Test]
        public void AKnockdown_LaysTheTargetDown_UntouchableUntilItStands()
        {
            WalkTo(Close);
            Press(Sweep);
            Until(() => _fight.HitStop > 0);
            var victim = _fight.Opponent;
            Assert.That(victim.Action, Is.EqualTo(FighterAction.Down));
            Assert.That(victim.GetsUp, Is.True);
            var health = victim.Health;
            while (_fight.HitStop > 0) Tick();

            var ticks = 0;
            for (; victim.Action == FighterAction.Down; ticks++)
            {
                Assert.That(ticks, Is.LessThan(200));
                Press(ticks % 5 == 0 ? Palm : None);
                Assert.That(victim.Health, Is.EqualTo(health), "Nobody is hit on the floor");
            }

            Assert.That(ticks, Is.InRange(_marrow.FindMove("leg-sweep").Hit.Knockdown, _marrow.FindMove("leg-sweep").Hit.Knockdown + 1));
        }

        [Test]
        public void AGuardedSweep_ThrowsNobody()
        {
            WalkTo(Close);
            _fight.Tick(new FighterInput(Sweep, Palm), new FighterInput(FighterButtons.Back, None));
            while (_fight.HitStop == 0) _fight.Tick(default, new FighterInput(FighterButtons.Back, None));
            Assert.That(_fight.Opponent.Action, Is.EqualTo(FighterAction.BlockStun));
        }

        [TestCase(Heavy, "flying-kick")]
        [TestCase(Palm, "falling-bell")]
        [TestCase(Heavy | FighterButtons.Forward, "flying-kick")]
        public void AnAttackOutOfADashForward_IsAStrikeOfItsOwn(FighterButtons press, string expected)
        {
            Dash(FighterButtons.Forward);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.DashForward));
            Press(press);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.Attack));
            Assert.That(_fight.Fighter.Move.Id, Is.EqualTo(expected));
        }

        [Test]
        public void ADashBack_IsNotCutShortByAStrike()
        {
            Dash(FighterButtons.Back);
            Press(Heavy);
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.DashBack));
        }

        [Test]
        public void ADashAttack_ComesOnlyOutOfADash()
        {
            Press(Heavy);
            Assert.That(_fight.Fighter.Move.Id, Is.EqualTo("spinning-back-kick"));
        }

        private void Dash(FighterButtons direction)
        {
            _fight.Tick(new FighterInput(direction, direction), default);
            Tick();
            _fight.Tick(new FighterInput(direction, direction), default);
            Tick();
        }

        private List<CombatEvent> Land(FighterButtons[] presses)
        {
            var landed = new List<CombatEvent>();
            var next = 1;
            Press(presses[0]);
            for (var i = 0; i < 250; i++)
            {
                var press = _fight.HitStop > 0 && next == landed.Count && next < presses.Length ? presses[next++] : None;
                Press(press);
                landed.AddRange(_fight.Events.Where(e => e.Kind == CombatEventKind.HitLanded));
            }

            return landed;
        }

        private void WalkTo(int distance)
        {
            while (_fight.Distance > distance) _fight.Tick(new FighterInput(FighterButtons.Forward, None), default);
            Tick();
        }

        private void Press(FighterButtons buttons) =>
            _fight.Tick(new FighterInput(buttons, buttons & FighterButtons.Attacks), default);

        private void Tick() => _fight.Tick(default, default);

        private void Until(System.Func<bool> done)
        {
            for (var i = 0; !done(); i++)
            {
                Assert.That(i, Is.LessThan(100), "It never happened.");
                Tick();
            }
        }
    }
}
