using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Isolde leaps: down on somebody with both boots, or along the rails. She is the player, Marrow the opponent.</summary>
    public sealed class LeapTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const FighterButtons DeadDrop = FighterButtons.Special | FighterButtons.Down;
        private const FighterButtons Railshot = FighterButtons.Special | FighterButtons.Forward;

        private FighterData _isoldeData;
        private Fight _fight;

        private FighterState Isolde => _fight.Fighter;
        private FighterState Marrow => _fight.Opponent;

        [SetUp]
        public void SetUp()
        {
            _isoldeData = Load("isolde-kray");
            _fight = Fight.Duel(_isoldeData, Load("marrow-quill"));
        }

        [Test]
        public void ALeap_IsHighestInItsMiddle_AndOnTheFloorAtBothEnds()
        {
            var leap = new Leap(1000, 8, 28);
            Assert.That(leap.HeightAt(8), Is.Zero);
            Assert.That(leap.HeightAt(9), Is.EqualTo(190));
            Assert.That(leap.HeightAt(18), Is.EqualTo(1000));
            Assert.That(leap.HeightAt(27), Is.EqualTo(190));
            Assert.That(leap.HeightAt(28), Is.Zero);
            Assert.That(default(Leap).HeightAt(5), Is.Zero);
        }

        [Test]
        public void ALeap_ThatCannotBe_IsRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new Leap(0, 8, 28));
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new Leap(500, 8, 9));
            var hit = new MoveHit(new HitBox(900, 0, 1000, 100), 5, 0, 5, 0, 20, 10, 100, 1);
            MoveData Move(int advanceAfter, Leap leap) => new MoveData(
                "leap", FighterButtons.Heavy, MoveDirection.Any, null, new MoveFrames(10, 3, 10), hit, 500,
                advanceAfter: advanceAfter, leap: leap);
            Assert.DoesNotThrow(() => Move(9, new Leap(500, 5, 23)));
            Assert.Throws<ArgumentException>(() => Move(0, new Leap(500, 5, 24)));
            Assert.Throws<ArgumentOutOfRangeException>(() => Move(10, default));
        }

        [Test]
        public void SheStandsStill_UntilHerFeetLeaveTheFloor_AndThenCrossesAllOfIt()
        {
            foreach (var id in new[] { "dead-drop", "railshot" })
            {
                var move = _isoldeData.FindMove(id);
                Assert.That(move.AdvanceAfter, Is.EqualTo(move.Leap.Leaves), id);
                for (var frame = 1; frame <= move.AdvanceAfter; frame++) Assert.That(move.AdvanceOnFrame(frame), Is.Zero, id);
                Assert.That(move.AdvanceOnFrame(move.AdvanceAfter + 1), Is.GreaterThan(0), id);
                Assert.That(
                    Enumerable.Range(1, move.Frames.Total).Sum(move.AdvanceOnFrame), Is.EqualTo(move.Advance), id);
            }
        }

        [Test]
        public void DeadDrop_HitsWithTheBoots_AndThenLaunchesFromTheFloor()
        {
            WalkTo(1900);
            var before = Marrow.Health;
            var hits = HitsOf(DeadDrop, out var after);
            Assert.That(hits, Is.EqualTo(new[] { 25, 31 }));
            Assert.That(after[0], Is.EqualTo(FighterAction.HitStun), "The boots only bend them.");
            Assert.That(after[1], Is.EqualTo(FighterAction.Airborne));
            Assert.That(Marrow.RiseSpeed, Is.EqualTo(80));
            Assert.That(before - Marrow.Health, Is.EqualTo(14));
        }

        [Test]
        public void Railshot_CrossesTheRoomInFourTicks_AndThrowsThemDown()
        {
            WalkTo(2400);
            var before = Marrow.Health;
            Tick(Railshot);
            while (Isolde.Frame < 16) Tick();
            Assert.That(_fight.Distance, Is.EqualTo(2400).Within(60), "She waits between the rails.");
            while (Marrow.Action != FighterAction.Down) Tick();
            Assert.That(Isolde.Frame, Is.EqualTo(21));
            Assert.That(before - Marrow.Health, Is.EqualTo(_isoldeData.FindMove("railshot").Hit.Damage));
        }

        [Test]
        public void ALowStrike_GoesUnderHer()
        {
            var sweep = _isoldeData.FindMove("low-sweep");
            // Isolde against Isolde, because she has a sweep.
            _fight = Fight.Duel(_isoldeData, _isoldeData);
            WalkTo(900);
            FillPower();
            Tick(DeadDrop);
            while (Isolde.Frame < 14 - sweep.Frames.FirstActiveFrame + 1) Tick();
            var health = Isolde.Health;
            Tick(None, FighterButtons.Palm | FighterButtons.Down);
            var isMet = false;
            for (var i = 0; i < 16; i++)
            {
                Tick();
                isMet |= Isolde.Action != FighterAction.Attack;
            }

            Assert.That(Marrow.Move, Is.SameAs(sweep));
            Assert.That(Marrow.Frame, Is.GreaterThan(sweep.Frames.FirstActiveFrame));
            Assert.That(isMet, Is.False);
            Assert.That(Isolde.Health, Is.EqualTo(health));
        }

        [Test]
        public void WhoeverHitsHerInTheLeap_KnocksHerOutOfTheAir()
        {
            WalkTo(900);
            FillPower();
            Tick(DeadDrop);
            // The jab meets her on frame 10, on her way up.
            while (Isolde.Frame < 10 - Marrow.Data.FindMove("jab").Frames.FirstActiveFrame) Tick();
            Tick(None, FighterButtons.Light);
            var height = 0;
            while (Isolde.Action == FighterAction.Attack)
            {
                height = Isolde.LeapHeight;
                Tick();
            }

            Assert.That(height, Is.GreaterThan(500), "She was still on the floor, so this shows nothing.");
            Assert.That(Isolde.Action, Is.EqualTo(FighterAction.Airborne));
            Assert.That(Isolde.Height, Is.GreaterThan(height - 200), "She falls from where she was.");
            Assert.That(Isolde.LeapHeight, Is.Zero);
        }

        /// <summary>Both go 400 mm on one tick there, so from arm's length they would end on the very same point. The fight broke down.</summary>
        [Test]
        public void TwoRailshotsAtEachOther_StopInFrontOfEachOther([Values(0, 5, 10, 20)] int stepsBefore, [Values(0, 1, 2, 3)] int later)
        {
            _fight = Fight.Duel(_isoldeData, _isoldeData);
            FillPower();
            for (var i = 0; i < stepsBefore; i++) _fight.Tick(new FighterInput(FighterButtons.Forward, None));
            var closest = 2 * _isoldeData.Movement.BodyRadius;
            for (var i = 0; i < 60; i++)
            {
                Tick(i == 0 ? Railshot : None, i == later ? Railshot : None);
                Assert.That(_fight.Distance, Is.GreaterThanOrEqualTo(closest - 1), $"Tick {i}");
                Assert.That(Isolde.Position.X, Is.LessThan(Marrow.Position.X), $"Tick {i}: they went through each other.");
            }
        }

        [Test]
        public void ASidestep_LeavesHerWideOpen([Values(DeadDrop, Railshot)] FighterButtons press)
        {
            WalkTo(1700);
            var health = Marrow.Health;
            Tick(press);
            while (Isolde.Frame < 12) Tick();
            Tick(None, FighterButtons.SidestepLeft);
            while (Isolde.Move != null && Isolde.Frame <= Isolde.Move.Frames.Startup + Isolde.Move.Frames.Active) Tick();
            Assert.That(Marrow.Health, Is.EqualTo(health));
            Assert.That(Isolde.Move.Frames.Total - Isolde.Frame, Is.GreaterThanOrEqualTo(27));
        }

        private int[] HitsOf(FighterButtons press, out List<FighterAction> after)
        {
            var hits = new List<int>();
            after = new List<FighterAction>();
            Tick(press);
            while (Isolde.Action == FighterAction.Attack)
            {
                foreach (var combatEvent in _fight.Events)
                {
                    if (combatEvent.Kind != CombatEventKind.HitLanded) continue;
                    hits.Add(combatEvent.Frame);
                    after.Add(Marrow.Action);
                    if (hits.Count == 2) return hits.ToArray();
                }

                Tick();
            }

            return hits.ToArray();
        }

        private void FillPower() => _fight.FillPowerOfBoth();

        private void WalkTo(int distance)
        {
            for (var i = 0; i < 200 && _fight.Distance > distance; i++) _fight.Tick(new FighterInput(FighterButtons.Forward, None));
            for (var i = 0; i < 200 && _fight.Distance < distance; i++) _fight.Tick(new FighterInput(FighterButtons.Back, None));
            for (var i = 0; i < 26; i++) Tick();
            FillPower();
        }

        private void Tick(FighterButtons isolde = None, FighterButtons other = None) =>
            _fight.Tick(Press(isolde), Press(other));

        private static FighterInput Press(FighterButtons press) =>
            new FighterInput(press, press & (FighterButtons.Attacks | FighterButtons.Sidesteps));

        private static FighterData Load(string id) => FighterFile.Parse(
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{id}.json").text);
    }
}
