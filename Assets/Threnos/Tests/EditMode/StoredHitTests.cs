using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Vesper keeps a guarded strike and gives it back. Vesper is the player here, Marrow the opponent.</summary>
    public sealed class StoredHitTests
    {
        private const int Closest = 800;
        private const FighterButtons None = FighterButtons.None;
        private const FighterButtons Light = FighterButtons.Light;
        private const FighterButtons Heavy = FighterButtons.Heavy;
        private const FighterButtons Palm = FighterButtons.Palm;
        private const FighterButtons Special = FighterButtons.Special;
        private const FighterButtons Down = FighterButtons.Down;
        private const FighterButtons Forward = FighterButtons.Forward;
        private const FighterButtons Back = FighterButtons.Back;
        private const int Close = 900;

        private FighterData _vesperData;
        private FighterData _marrowData;
        private Fight _fight;

        private FighterState Vesper => _fight.Fighter;
        private FighterState Marrow => _fight.Opponent;

        [SetUp]
        public void SetUp()
        {
            _vesperData = Load("vesper-lune");
            _marrowData = Load("marrow-quill");
            _fight = Fight.Duel(_vesperData, _marrowData);
            WalkTo(Close);
        }

        [Test]
        public void File_HoldsWhatThePlanSays()
        {
            Assert.That(_vesperData.Health, Is.EqualTo(320));
            Assert.That((_vesperData.Store.Most, _vesperData.Store.Ticks), Is.EqualTo((25, 300)));
            Assert.That(_vesperData.Moves.Count, Is.EqualTo(14));
            Assert.That(_vesperData.Finisher.Total, Is.EqualTo(420));
            Assert.That(_marrowData.Store, Is.Null);
        }

        [TestCase(Light, "jab", 5)]
        [TestCase(Heavy, "spinning-back-kick", 20)]
        [TestCase(Forward | Heavy, "knee", 14)]
        [TestCase(Special, "last-chord", 25)]
        public void AGuardedStrike_IsStoredWithItsFullDamage_AtMostTwentyFive(FighterButtons press, string id, int stored)
        {
            _fight.FillPowerOfBoth();
            var lost = _marrowData.FindMove(id).Hit.BlockDamage;
            Guard(press);
            Assert.That(Vesper.HitBy.Id, Is.EqualTo(id));
            Assert.That(Vesper.Stored, Is.EqualTo(stored));
            Assert.That(Vesper.Health, Is.EqualTo(320 - lost));
            var kept = _fight.Events.Single(e => e.Kind == CombatEventKind.HitStored);
            Assert.That((kept.By, kept.Damage), Is.EqualTo((Vesper, stored)));
        }

        [Test]
        public void Marrow_StoresNothing()
        {
            Tick(Light, Light, Back);
            Until(() => Happened(CombatEventKind.HitBlocked), None, Back);
            Assert.That(Marrow.Stored, Is.Zero);
            Assert.That(Happened(CombatEventKind.HitStored), Is.False);
        }

        [Test]
        public void AStrongerStrike_ReplacesAWeakerOne_ButNotTheOtherWayRound()
        {
            Guard(Light);
            Settle();
            Guard(Heavy);
            Assert.That(Vesper.Stored, Is.EqualTo(20));
            Settle();
            Guard(Light);
            Assert.That(Vesper.Stored, Is.EqualTo(20));
        }

        [Test]
        public void TheStoredStrike_FadesThreeHundredTicksAfterTheLastGuard_AndTheFreezeDoesNotCount()
        {
            Guard(Light);
            while (_fight.HitStop > 0) Tick(None, None, None);
            for (var i = 0; i < 299; i++) Tick(None, None, None);
            Assert.That(Vesper.Stored, Is.EqualTo(5));
            Tick(None, None, None);
            Assert.That(Vesper.Stored, Is.Zero);
            Assert.That(Happened(CombatEventKind.StoredHitLost), Is.True);
            for (var i = 0; i < 10; i++)
            {
                Tick(None, None, None);
                Assert.That(Happened(CombatEventKind.StoredHitLost), Is.False, "It is lost only once.");
            }
        }

        [Test]
        public void ACleanHit_KnocksItOut()
        {
            Guard(Heavy);
            Settle();
            Tick(None, None, Light, Light);
            Until(() => Happened(CombatEventKind.HitLanded), None, None);
            Assert.That(Vesper.Stored, Is.Zero);
            Assert.That(Happened(CombatEventKind.StoredHitLost), Is.True);
        }

        [Test]
        public void ANewRound_StartsEmpty()
        {
            Guard(Heavy);
            _fight.Reset();
            Assert.That(Vesper.Stored, Is.Zero);
        }

        [TestCase(None, false, "palm")]
        [TestCase(None, true, "answer")]
        [TestCase(Back, true, "answer")]
        [TestCase(Forward, true, "uppercut")]
        [TestCase(Down, true, "leg-sweep")]
        public void Palm_BecomesTheAnswer_OnlyWhileSomethingIsStored(FighterButtons held, bool stores, string expected)
        {
            if (stores)
            {
                Guard(Light);
                Settle();
            }

            Tick(held | Palm, Palm, None);
            Assert.That(Vesper.Move.Id, Is.EqualTo(expected));
            Assert.That(Vesper.Stored, Is.EqualTo(stores && expected != "answer" ? 5 : 0));
        }

        [TestCase(Light, 13)]
        [TestCase(Heavy, 28)]
        public void TheAnswer_DealsEightAndTheStoredStrike_OnFrameSixteen(FighterButtons press, int damage)
        {
            Guard(press);
            Settle();
            var (health, power) = (Marrow.Health, Vesper.Power);
            Tick(Palm, Palm, None);
            var frame = 1;
            while (!Happened(CombatEventKind.HitLanded))
            {
                Tick(None, None, None);
                frame++;
                Assert.That(frame, Is.LessThan(17));
            }

            Assert.That(frame, Is.EqualTo(16));
            Assert.That(health - Marrow.Health, Is.EqualTo(damage));
            Assert.That(Vesper.Power - power, Is.InRange(0, 1), "Only the power that comes by itself.");
        }

        [Test]
        public void TheAnswer_ReachesFarAway_AndIsGoneEvenIfItMisses()
        {
            Guard(Heavy);
            Settle();
            BackOffTo(2700);
            Tick(Palm, Palm, None);
            Until(() => Happened(CombatEventKind.HitLanded), None, None);

            Guard(Heavy);
            Settle();
            BackOffTo(3000);
            Tick(Palm, Palm, None);
            for (var i = 0; i < 60; i++)
            {
                Assert.That(Happened(CombatEventKind.HitLanded), Is.False);
                Tick(None, None, None);
            }

            Assert.That(Vesper.Stored, Is.Zero);
        }

        [Test]
        public void ASidestep_DodgesTheAnswer()
        {
            Guard(Heavy);
            Settle();
            BackOffTo(1500);
            Tick(Palm, Palm, None);
            for (var i = 0; i < 4; i++) Tick(None, None, None);
            Tick(None, None, None, FighterButtons.SidestepLeft);
            for (var i = 0; i < 45; i++)
            {
                Assert.That(Happened(CombatEventKind.HitLanded) || Happened(CombatEventKind.HitBlocked), Is.False);
                Tick(None, None, None);
            }
        }

        [Test]
        public void InACombo_TheStoredStrikeShrinksLikeTheRest()
        {
            var answer = _vesperData.FindMove("answer");
            Assert.That(ComboRules.DamageOf(answer, 0, 20), Is.EqualTo(28));
            Assert.That(ComboRules.DamageOf(answer, 2, 20), Is.EqualTo(25));
            Guard(Heavy);
            Settle();
            WalkTo(Close);
            var health = Marrow.Health;
            Tick(Light, Light, None);
            Until(() => _fight.HitStop > 0, None, None);
            Tick(Palm, Palm, None);
            Until(() => Vesper.Move != null && Vesper.Move.Id == "answer", None, None);
            Until(() => Happened(CombatEventKind.HitLanded), None, None);
            Assert.That(health - Marrow.Health, Is.EqualTo(6 + 28));
        }

        [Test]
        public void WhenBothHitAtOnce_TheStoredStrikeStillCounts([Values] bool vesperIsThePlayer)
        {
            _fight = vesperIsThePlayer ? Fight.Duel(_vesperData, _marrowData) : Fight.Duel(_marrowData, _vesperData);
            var (vesper, marrow) = vesperIsThePlayer ? (_fight.Fighter, _fight.Opponent) : (_fight.Opponent, _fight.Fighter);
            void Both(FighterButtons v, FighterButtons vp, FighterButtons m, FighterButtons mp)
            {
                var (a, b) = (new FighterInput(v, vp), new FighterInput(m, mp));
                if (vesperIsThePlayer) _fight.Tick(a, b);
                else _fight.Tick(b, a);
            }

            while (_fight.Distance > Close) Both(Forward, None, Forward, None);
            Both(Back, None, Heavy, Heavy);
            while (!Happened(CombatEventKind.HitStored)) Both(Back, None, None, None);
            for (var i = 0; i < 60; i++) Both(None, None, None, None);
            while (_fight.Distance > Close) Both(Forward, None, None, None);
            var health = marrow.Health;

            // The answer hits on frame 16 and the kick on frame 14.
            Both(Palm, Palm, None, None);
            Both(None, None, None, None);
            Both(None, None, Heavy, Heavy);
            for (var i = 0; i < 13; i++) Both(None, None, None, None);
            Assert.That(_fight.Events.Count(e => e.Kind == CombatEventKind.HitLanded), Is.EqualTo(2));
            Assert.That(health - marrow.Health, Is.EqualTo(28));
            Assert.That(vesper.Action, Is.EqualTo(FighterAction.HitStun));
        }

        [TestCase(Light, "jab", 15)]
        [TestCase(Heavy, "spinning-back-kick", 25)]
        [TestCase(Forward | Heavy, "knee", 24)]
        public void StillWater_CatchesAStrike_StoresItWithTenMore_AndLeavesTheAttackerReeling(
            FighterButtons press, string id, int stored)
        {
            _fight.FillPowerOfBoth();
            var startup = _marrowData.FindMove(id).Frames.Startup;
            Tick(None, None, press, press & FighterButtons.Attacks);
            for (var i = 0; i < startup - 4; i++) Tick(None, None, None);
            Tick(Down | Special, Special, None);
            Assert.That(Vesper.Move.Id, Is.EqualTo("still-water"));
            Assert.That(Vesper.Power, Is.EqualTo(75));
            Until(() => Happened(CombatEventKind.HitCaught), None, None);

            Assert.That(Vesper.Health, Is.EqualTo(320));
            Assert.That(Vesper.Stored, Is.EqualTo(stored));
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.HitStun));
            Assert.That(Happened(CombatEventKind.HitLanded) || Happened(CombatEventKind.HitBlocked), Is.False);

            // The answer comes in time, although the attacker tries to guard.
            var health = Marrow.Health;
            Tick(Palm, Palm, Back);
            Until(() => Happened(CombatEventKind.HitLanded), None, Back);
            Assert.That(health - Marrow.Health, Is.EqualTo(8 + stored));
        }

        [TestCase(Down | Heavy, "low-kick", CombatEventKind.HitLanded)]
        [TestCase(Down | Palm, "leg-sweep", CombatEventKind.HitLanded)]
        [TestCase(Special, "last-chord", CombatEventKind.FinisherStarted)]
        public void StillWater_DoesNotStop_WhatGoesUnderIt_OrAFinisher(FighterButtons press, string id, CombatEventKind expected)
        {
            _fight.FillPowerOfBoth();
            Tick(None, None, press, press & FighterButtons.Attacks);
            Assert.That(Marrow.Move.Id, Is.EqualTo(id));
            for (var i = 0; i < _marrowData.FindMove(id).Frames.Startup - 6; i++) Tick(None, None, None);
            Tick(Down | Special, Special, None);
            Until(() => Happened(expected), None, None);
            Assert.That(Vesper.Stored, Is.Zero);
        }

        [Test]
        public void StillWater_IsOpenBeforeAndAfter_AndHitsNobody()
        {
            _fight.FillPowerOfBoth();
            Tick(Down | Special, Special, None);
            for (var i = 0; i < 12; i++) Tick(None, None, Back);
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.WalkBack), "There is nothing to guard against.");
            while (Vesper.Action == FighterAction.Attack)
            {
                Assert.That(Happened(CombatEventKind.HitLanded), Is.False);
                Tick(None, None, None);
            }

            WalkTo(Close);
            Tick(Down | Special, Special, None);
            for (var i = 0; i < 14; i++) Tick(None, None, None);
            Tick(None, None, Light, Light);
            Until(() => Happened(CombatEventKind.HitLanded), None, None);
        }

        [Test]
        public void GroundToll_HitsBesideHim_WhereASidestepEnds()
        {
            _fight.FillPowerOfBoth();
            Tick(Forward | Special, Special, None, FighterButtons.SidestepRight);
            Assert.That(Vesper.Move.Id, Is.EqualTo("ground-toll"));
            Until(() => Happened(CombatEventKind.HitLanded), None, None);
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Down));
            Assert.That(Marrow.Health, Is.EqualTo(280));
        }

        [Test]
        public void FullMoon_TakesSixty_InSixBlowsAndABurst()
        {
            _fight.FillPowerOfBoth();
            var damage = new List<int>();
            Tick(Special, Special, None);
            for (var i = 0; i < 460; i++)
            {
                Tick(None, None, None);
                damage.AddRange(_fight.Events
                    .Where(e => e.Kind is CombatEventKind.FinisherStrike or CombatEventKind.FinisherBurst).Select(e => e.Damage));
            }

            Assert.That(damage, Is.EqualTo(new[] { 4, 4, 4, 4, 4, 4, 36 }));
            Assert.That(Marrow.Health, Is.EqualTo(240));
        }

        [Test]
        public void AMoveThatNeedsAStore_FailsWithoutOne()
        {
            Assert.Throws<System.ArgumentException>(() => new FighterData(
                "Test", 100, 100, 0, _vesperData.Movement, new[] { _vesperData.FindMove("answer") }, null));
        }

        /// <summary>Whatever is tapped, with a full store and from the edge of the arena too, the victim gets a way out.</summary>
        [Test]
        public void NoTapping_KeepsTheVictimStunnedForever([Values(1, 4, 5, 7, 12)] int gap)
        {
            var longest = 0;
            var random = new System.Random(gap);
            var strikes = new[]
            {
                Light, Heavy, Palm, Down | Heavy, Forward | Palm, Down | Palm, Down | Special, Forward | Special,
            };
            for (var plan = 0; plan < 60; plan++)
            {
                _fight.Reset();
                _fight.FillPowerOfBoth();
                WalkTo(Close);
                Guard(Heavy);
                for (var tick = 0; tick < 900; tick++)
                {
                    var press = tick % gap != 0 ? None : plan < strikes.Length ? strikes[plan] : strikes[random.Next(strikes.Length)];
                    Tick(press | (plan % 2 == 0 ? Forward : None), press & FighterButtons.Attacks, None);
                    longest = System.Math.Max(longest, Marrow.ComboHits);
                }
            }

            Assert.That(longest, Is.InRange(2, 8));
        }

        /// <summary>
        /// Two bodies that press together are placed one after the other, which can round them a millimeter or two
        /// differently on the other side. That is older than stored hits and grows from there, so both fights start again
        /// when it happens. Until then everything has to be exactly the same.
        /// </summary>
        [Test]
        public void SwappedSides_GiveTheSwappedFight_AndTheSameEveryTime()
        {
            var random = new System.Random(8);
            var other = Fight.Duel(_marrowData, _vesperData);
            var again = Fight.Duel(_vesperData, _marrowData);
            _fight.Reset();
            var (stored, caught) = (0, 0);
            var apart = 0;
            for (var tick = 0; tick < 90000; tick++)
            {
                if (tick % 600 == 0 || apart > 0)
                {
                    foreach (var fight in new[] { _fight, other, again })
                    {
                        fight.Reset();
                        fight.FillPowerOfBoth();
                    }
                }

                var (first, second) = (Random(random), Random(random));
                _fight.Tick(first, second);
                other.Tick(second, first);
                again.Tick(first, second);
                Assert.That(Shape(other.Opponent, other.Fighter), Is.EqualTo(Shape(Vesper, Marrow)), $"Tick {tick}");
                Assert.That(Shape(again.Fighter, again.Opponent), Is.EqualTo(Shape(Vesper, Marrow)), $"Tick {tick}");
                apart = Mathf.Max(
                    Apart(Vesper.Position, other.Opponent.Position), Apart(Marrow.Position, other.Fighter.Position));
                if (apart > 0)
                {
                    Assert.That(apart, Is.LessThanOrEqualTo(2), $"Tick {tick}");
                    Assert.That(_fight.Distance, Is.LessThanOrEqualTo(Closest + 2), $"Tick {tick}");
                }

                stored += _fight.Events.Count(e => e.Kind == CombatEventKind.HitStored);
                caught += _fight.Events.Count(e => e.Kind == CombatEventKind.HitCaught);
            }

            Assert.That(stored, Is.GreaterThan(10));
            Assert.That(caught, Is.GreaterThan(0));
        }

        /// <summary>The other side of the arena is this one turned around its middle.</summary>
        private static int Apart(GroundPosition here, GroundPosition turned) =>
            Mathf.Max(Mathf.Abs(here.X + turned.X), Mathf.Abs(here.Z + turned.Z));

        private static (int, int, int, FighterAction, FighterAction) Shape(FighterState vesper, FighterState marrow) =>
            (vesper.Health, marrow.Health, vesper.Stored, vesper.Action, marrow.Action);

        private static FighterInput Random(System.Random random)
        {
            var held = random.Next(3) == 0 ? (FighterButtons)random.Next(512) : random.Next(3) == 0 ? Back : Forward;
            return new FighterInput(held, random.Next(12) == 0 ? (FighterButtons)random.Next(512) : None);
        }

        private static FighterData Load(string name) =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{name}.json").text);

        private bool Happened(CombatEventKind kind) => _fight.Events.Any(e => e.Kind == kind);

        private void WalkTo(int distance)
        {
            Until(() => _fight.Distance <= distance, Forward, None);
            Tick(None, None, None);
        }

        private void BackOffTo(int distance)
        {
            Until(() => _fight.Distance >= distance, Back, Back);
            Tick(None, None, None);
        }

        /// <summary>Marrow strikes from close up and Vesper guards it.</summary>
        private void Guard(FighterButtons press)
        {
            WalkTo(Close);
            Tick(Back, None, press, press & FighterButtons.Attacks);
            Until(() => Happened(CombatEventKind.HitBlocked), Back, None);
        }

        /// <summary>Until both can act again.</summary>
        private void Settle() => Until(() => Vesper.Action == FighterAction.Idle && Marrow.Action == FighterAction.Idle, None, None);

        private void Until(System.Func<bool> done, FighterButtons vesper, FighterButtons marrow)
        {
            for (var i = 0; !done(); i++)
            {
                Assert.That(i, Is.LessThan(300), "It never happened.");
                Tick(vesper, None, marrow);
            }
        }

        private void Tick(FighterButtons vesper, FighterButtons pressed, FighterButtons marrow, FighterButtons marrowPressed = None) =>
            _fight.Tick(new FighterInput(vesper, pressed), new FighterInput(marrow, marrowPressed));
    }
}
