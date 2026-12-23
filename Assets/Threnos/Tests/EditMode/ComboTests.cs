using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Which strikes can follow which, and why no combo goes on forever.</summary>
    public sealed class ComboTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const FighterButtons Light = FighterButtons.Light;
        private const FighterButtons Heavy = FighterButtons.Heavy;
        private const FighterButtons Palm = FighterButtons.Palm;
        private const FighterButtons TwinPalm = FighterButtons.Forward | FighterButtons.Palm;
        private const FighterButtons Sweep = FighterButtons.Down | FighterButtons.Palm;
        private const FighterButtons LowKick = FighterButtons.Down | FighterButtons.Heavy;
        private const FighterButtons Knee = FighterButtons.Forward | FighterButtons.Heavy;
        private const int Close = 900;

        /// <summary>Marrow has ten strikes that leave the target standing, and each can land once in full. Then comes one that
        /// throws it on the floor, and the hurricane kick does that with its third hit.</summary>
        private const int MostHits = 13;

        private Fight _fight;

        [SetUp]
        public void SetUp()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json");
            var marrow = FighterFile.Parse(file.text);
            _fight = Fight.Duel(marrow, marrow);
            WalkIn();
        }

        [TestCase("palm,jab,cross", TwinPalm, Light, Light)]
        [TestCase("spinning-back-kick,palm", Heavy, TwinPalm)]
        [TestCase("jab,cross,elbow,palm", Light, Light, Light, TwinPalm)]
        [TestCase("knee,jab,cross,elbow", Knee, Light, Light, Light)]
        [TestCase("knee,low-kick,palm", Knee, LowKick, TwinPalm)]
        [TestCase("uppercut,rising-elbow,palm,spinning-back-kick", Palm, Palm, TwinPalm, Heavy)]
        public void ACleanHit_GoesOnWithAnyStrikeNotUsedYet(string expected, params FighterButtons[] presses)
        {
            Assert.That(string.Join(",", Play(presses, guardAfterFirst: false).Select(e => e.Move.Id)), Is.EqualTo(expected));
        }

        [Test]
        public void TheSameStrike_DoesNotFollowItself()
        {
            Press(TwinPalm);
            Until(() => _fight.HitStop > 0);
            Press(TwinPalm);
            for (var i = 0; i < 25; i++)
            {
                Assert.That(_fight.Fighter.Frame == 1 && _fight.Fighter.Action == FighterAction.Attack, Is.False);
                Tick();
            }
        }

        [TestCase(Palm)]
        [TestCase(Heavy)]
        public void ABlockedStrike_StillEndsTheRow(FighterButtons press)
        {
            _fight.Tick(new FighterInput(press, press), new FighterInput(FighterButtons.Back, None));
            while (_fight.HitStop == 0) _fight.Tick(default, new FighterInput(FighterButtons.Back, None));
            var move = _fight.Fighter.Move;
            Press(Light);
            for (var frame = _fight.Fighter.Frame; frame < move.Frames.Total; frame = _fight.Fighter.Frame)
            {
                Assert.That(_fight.Fighter.Move, Is.SameAs(move));
                Tick();
            }
        }

        [Test]
        public void AFollowUp_StartsAsSoonAsTheFreezeEnds()
        {
            Press(Light);
            Until(() => _fight.HitStop > 0);
            Press(Light);
            while (_fight.HitStop > 0) Tick();
            Tick();
            Assert.That(_fight.Fighter.Move.Id, Is.EqualTo("cross"));
        }

        [Test]
        public void Damage_FallsWithEachStrikeAfterTheSecond_ButNotForSpecials()
        {
            var marrow = _fight.Fighter.Data;
            var kick = marrow.FindMove("spinning-back-kick");
            var expected = new[] { 20, 20, 18, 16, 14, 12, 10, 10, 10 };
            Assert.That(Enumerable.Range(0, 9).Select(hits => ComboRules.DamageOf(kick, hits)), Is.EqualTo(expected));
            Assert.That(ComboRules.DamageOf(marrow.FindMove("needle-step"), 8), Is.EqualTo(12));
        }

        [Test]
        public void Stun_IsHalvedForARepeatedStrike_AndShrinksInALongCombo()
        {
            var jab = _fight.Fighter.Data.FindMove("jab");
            var expected = new[] { 16, 16, 16, 16, 16, 15, 14, 13, 12, 11, 10, 9, 8, 8, 8 };
            Assert.That(Enumerable.Range(0, 15).Select(hits => ComboRules.StunOf(jab, hits, false)), Is.EqualTo(expected));
            Assert.That(ComboRules.StunOf(jab, 1, true), Is.EqualTo(8));
        }

        /// <summary>Whatever is tapped, and even pressed into a corner, the victim gets a way out.</summary>
        [Test]
        public void NoTapping_KeepsTheVictimStunnedForever([Values(1, 4, 5, 7, 12)] int gap, [Values] bool holdsForward)
        {
            var longest = 0;
            var random = new System.Random(gap);
            var strikes = new[] { Light, Heavy, Palm, LowKick, Knee, TwinPalm, Sweep };
            for (var plan = 0; plan < 60; plan++)
            {
                _fight.Reset();
                WalkIn();
                for (var tick = 0; tick < 900; tick++)
                {
                    // The first plans tap one button each, the others anything.
                    var press = tick % gap != 0 ? None : plan < strikes.Length ? strikes[plan] : strikes[random.Next(strikes.Length)];
                    var held = press | (holdsForward ? FighterButtons.Forward : None);
                    _fight.Tick(new FighterInput(held, press & FighterButtons.Attacks), default);
                    longest = System.Math.Max(longest, _fight.Opponent.ComboHits);
                }
            }

            Assert.That(longest, Is.InRange(2, MostHits));
        }

        [TestCase(Light, Light, Heavy)]
        [TestCase(Palm, Light, Light)]
        [TestCase(Heavy, Palm)]
        [TestCase(LowKick, Knee, Palm)]
        public void AfterTheFirstHit_HoldingBackDoesNotStopTheCombo(params FighterButtons[] presses)
        {
            Assert.That(Play(presses, guardAfterFirst: true), Has.Count.EqualTo(presses.Length));
        }

        /// <summary>Presses each step while the one before it is frozen.</summary>
        private List<CombatEvent> Play(FighterButtons[] presses, bool guardAfterFirst)
        {
            var landed = new List<CombatEvent>();
            var next = 1;
            Press(presses[0]);
            for (var i = 0; i < 250; i++)
            {
                var press = _fight.HitStop > 0 && next == landed.Count && next < presses.Length ? presses[next++] : None;
                var guard = guardAfterFirst && landed.Count > 0 ? FighterButtons.Back : None;
                _fight.Tick(new FighterInput(press, press & FighterButtons.Attacks), new FighterInput(guard, None));
                landed.AddRange(_fight.Events.Where(e => e.Kind == CombatEventKind.HitLanded));
            }

            return landed;
        }

        private void WalkIn()
        {
            while (_fight.Distance > Close) _fight.Tick(new FighterInput(FighterButtons.Forward, None), default);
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
