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
    /// <summary>Isolde kicks people into the air and keeps them there. She is the player here, Marrow the opponent.</summary>
    public sealed class JuggleTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const FighterButtons Light = FighterButtons.Light;
        private const FighterButtons Heavy = FighterButtons.Heavy;
        private const FighterButtons Palm = FighterButtons.Palm;
        private const FighterButtons Special = FighterButtons.Special;
        private const FighterButtons Down = FighterButtons.Down;
        private const FighterButtons Forward = FighterButtons.Forward;
        private const FighterButtons Back = FighterButtons.Back;
        private const int Close = 900;
        private const int PulledTo = 900;

        /// <summary>Whole millimeters round, on each axis and on each tick of a slide.</summary>
        private const int Rounding = 6;

        private FighterData _isoldeData;
        private FighterData _marrowData;
        private Fight _fight;

        private FighterState Isolde => _fight.Fighter;
        private FighterState Marrow => _fight.Opponent;

        [SetUp]
        public void SetUp()
        {
            _isoldeData = Load("isolde-kray");
            _marrowData = Load("marrow-quill");
            _fight = Fight.Duel(_isoldeData, _marrowData);
        }

        [Test]
        public void File_HoldsWhatThePlanSays()
        {
            Assert.That(_isoldeData.Health, Is.EqualTo(290));
            Assert.That(_isoldeData.Moves.Count, Is.EqualTo(14));
            Assert.That(_isoldeData.Finisher.Total, Is.EqualTo(218));
            Assert.That(
                _isoldeData.Moves.Where(move => move.Hit.Launch > 0).Select(move => move.Id),
                Is.EqualTo(new[] { "crane-kick", "dead-drop" }), "Only moves with a risk or a price launch.");
        }

        [Test]
        public void NobodyElseLaunches([Values("marrow-quill", "vesper-lune", "tamsin-rook")] string file) =>
            Assert.That(Load(file).Moves.All(move => move.Hit.Launch == 0), Is.True);

        [Test]
        public void TheCraneKick_LaunchesOnFrameFourteen_AndTheFlightIsAsLongAsGravitySays()
        {
            WalkTo(Close);
            Tick(Heavy | Forward);
            var frame = 1;
            for (; !Landed("crane-kick"); frame++) Tick();
            Assert.That(frame, Is.EqualTo(14));
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Airborne));
            Assert.That(Marrow.Height, Is.Zero, "They leave the floor on the next tick.");
            Assert.That(Marrow.StunTicks, Is.EqualTo(61));

            var highest = 0;
            var ticks = 0;
            while (Marrow.Action == FighterAction.Airborne)
            {
                Tick();
                if (_fight.HasAdvanced) ticks++;
                highest = Math.Max(highest, Marrow.Height);
            }

            Assert.That(ticks, Is.EqualTo(61));
            Assert.That(highest, Is.EqualTo(1365));
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Down));
            Assert.That(Marrow.FellFromAir, Is.True);
            Assert.That(Marrow.Frame, Is.Zero);
        }

        [Test]
        public void AfterTheFall_TheyStandAgain_FortyFourTicksLater()
        {
            LaunchUpClose();
            Until(() => Marrow.Action == FighterAction.Down);
            var ticks = 0;
            for (; Marrow.Action == FighterAction.Down; ticks++) Tick();
            Assert.That(ticks, Is.EqualTo(AirRules.DownTicks + 1), "Standing begins on the tick after.");
            Assert.That(Marrow.FellFromAir, Is.False);
            Assert.That(Marrow.Height, Is.Zero);
        }

        [Test]
        public void InTheAir_NobodyCanGuardOrAct()
        {
            LaunchUpClose();
            for (var i = 0; i < 30; i++)
            {
                _fight.Tick(default, new FighterInput(Back | Light, Light));
                Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Airborne));
            }
        }

        [Test]
        public void AHitInTheAir_CountsInTheSameCombo_AndLiftsLessEachTime()
        {
            LaunchUpClose();
            var rises = new List<int>();
            foreach (var press in new[] { Palm | Forward, Light, Light })
            {
                Press(press);
                rises.Add(Marrow.RiseSpeed);
                Assert.That(Marrow.Height, Is.GreaterThan(0));
            }

            Assert.That(rises, Is.EqualTo(new[] { 36, 30, 24 }));
            Assert.That(Marrow.AirHits, Is.EqualTo(4));
            Assert.That(Marrow.ComboHits, Is.EqualTo(4));
        }

        [Test]
        public void TheSameStrikeTwice_LiftsNobody()
        {
            var crane = _isoldeData.FindMove("crane-kick");
            var jab = _isoldeData.FindMove("straight-jab");
            Assert.That(AirRules.RiseOf(crane, 0, isRepeated: false), Is.EqualTo(92));
            Assert.That(AirRules.RiseOf(crane, 1, isRepeated: true), Is.Zero);
            Assert.That(AirRules.RiseOf(jab, 1, isRepeated: false), Is.EqualTo(36));
            Assert.That(AirRules.RiseOf(jab, 100, isRepeated: false), Is.Zero, "Never below 0.");
        }

        [Test]
        public void AKnockdown_InTheAir_SlamsThemToTheFloor()
        {
            LaunchUpClose();
            Press(Palm | Forward);
            Press(Heavy);
            Press(Heavy);
            Assert.That(Marrow.HitBy.Id, Is.EqualTo("hammer-heel"));
            Assert.That(Marrow.RiseSpeed, Is.EqualTo(-AirRules.SlamSpeed));
            Assert.That(Marrow.Height, Is.GreaterThan(500));
            Until(() => _fight.HitStop == 0);
            var ticks = 0;
            for (; Marrow.Action == FighterAction.Airborne; ticks++) Tick();
            Assert.That(ticks, Is.LessThanOrEqualTo(14));
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Down));
        }

        [Test]
        public void ALowStrike_GoesUnderSomebodyInTheAir()
        {
            var sweep = _isoldeData.FindMove("low-sweep").Hit.Box;
            Assert.That(sweep.Touches(800, 0, 180, 1800), Is.True);
            Assert.That(sweep.Touches(800, 0, 180, 1800, sweep.Top - 1), Is.True);
            Assert.That(sweep.Touches(800, 0, 180, 1800, sweep.Top), Is.False);
        }

        [Test]
        public void Recall_DragsInWhoeverIsInTheAir()
        {
            // So far away that Dead Drop only just gets there, and leaves them out of reach of her fists.
            WalkTo(1900);
            _fight.FillPower();
            Press(Special | Down);
            Until(() => Marrow.Action == FighterAction.Airborne);
            // It is a special, so nothing cuts it short. She has just enough time once it is over.
            // Pressed a little early, which the buffer keeps.
            Until(() => Isolde.Frame >= Isolde.Move.Frames.Total - 4);
            Assert.That(_fight.Distance, Is.GreaterThan(PulledTo + 50));
            Press(Palm);
            Assert.That(Marrow.HitBy.Id, Is.EqualTo("recall"));
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Airborne));
            for (var i = 0; i < 24; i++) Tick();
            Assert.That(_fight.Distance, Is.EqualTo(PulledTo).Within(Rounding));
        }

        [Test]
        public void Recall_DoesNotPullSomebodyWithFeetOnTheFloor()
        {
            WalkTo(2000);
            var before = _fight.Distance;
            Press(Palm);
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.HitStun));
            for (var i = 0; i < 24; i++) Tick();
            Assert.That(_fight.Distance, Is.GreaterThan(before));
        }

        [Test]
        public void Railshot_ShootsWhoeverIsInTheAir_ToTheFloor()
        {
            LaunchUpClose();
            _fight.FillPower();
            Until(() => Isolde.Action == FighterAction.Idle);
            Press(Special | Forward);
            Assert.That(Marrow.HitBy.Id, Is.EqualTo("railshot"));
            Assert.That(Marrow.RiseSpeed, Is.EqualTo(-AirRules.SlamSpeed));
            Until(() => Marrow.Action == FighterAction.Down);
            Assert.That(Marrow.FellFromAir, Is.True);
        }

        [TestCase(Heavy | Forward)]
        [TestCase(Special | Down)]
        [TestCase(Special | Forward)]
        public void AGuard_KeepsTheFeetOnTheFloor(FighterButtons press)
        {
            WalkTo(Close);
            _fight.FillPower();
            _fight.Tick(new FighterInput(press, press & FighterButtons.Attacks), Hold(Back));
            for (var i = 0; i < 80; i++)
            {
                _fight.Tick(default, Hold(Back));
                Assert.That(Marrow.Height, Is.Zero);
                Assert.That(Marrow.Action, Is.Not.EqualTo(FighterAction.Airborne));
            }

            Assert.That(Marrow.Health, Is.LessThan(300), "It never got there.");
        }

        [Test]
        public void ABlockedCraneKick_CanBePunished()
        {
            var crane = _isoldeData.FindMove("crane-kick");
            var left = crane.Frames.Total - crane.Frames.FirstActiveFrame - crane.Hit.BlockStun;
            Assert.That(left, Is.GreaterThan(_marrowData.FindMove("knee").Frames.FirstActiveFrame));
        }

        [Test]
        public void WhoeverIsBeatenInTheAir_FallsOnce_AndStaysDown()
        {
            WalkTo(Close);
            _fight = Beaten();
            LaunchUpClose();
            Assert.That(Marrow.Health, Is.Zero);
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Airborne));
            Assert.That(_fight.HitStop, Is.EqualTo(Fight.KnockoutHitStop));

            for (var i = 0; i < 400; i++)
            {
                _fight.Tick(new FighterInput(Light, i % 8 == 0 ? Light : None), default);
                Assert.That(Happened(CombatEventKind.HitLanded), Is.False, "Nobody hits the beaten.");
            }

            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Down));
            Assert.That(Marrow.GetsUp, Is.False);
        }

        [Test]
        public void TheFinisher_CatchesThemInTheAir()
        {
            LaunchUpClose();
            _fight.FillPower();
            Press(Special);
            Assert.That(Isolde.Action, Is.EqualTo(FighterAction.Finisher));
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Caught));
            Assert.That(Marrow.Height, Is.Zero);
        }

        [Test]
        public void TheFinisher_NailsThemToTheSpot()
        {
            WalkTo(Close);
            _fight.FillPower();
            Press(Special);
            var before = Marrow.Position;
            Until(() => Marrow.Action == FighterAction.Down);
            for (var i = 0; i < 60; i++) Tick();
            Assert.That(Marrow.Position, Is.EqualTo(before));
        }

        [Test]
        public void NoWayOfPressing_KeepsThemUpForever()
        {
            var presses = new[] { Light, Heavy, Heavy | Forward, Palm, Palm | Forward, Special | Down, Special | Forward };
            for (var seed = 1; seed <= 40; seed++)
            {
                _fight.Reset();
                WalkTo(Close);
                var random = new SeededRandom(seed);
                var inTheAir = 0;
                for (var i = 0; i < 1500; i++)
                {
                    _fight.FillPower();
                    var press = i % 4 == 0 ? presses[random.Next(presses.Length)] : None;
                    _fight.Tick(new FighterInput(press, press & FighterButtons.Attacks), default);
                    if (_fight.HasAdvanced) inTheAir = Marrow.Action == FighterAction.Airborne ? inTheAir + 1 : 0;
                    Assert.That(inTheAir, Is.LessThan(5 * CombatClock.TicksPerSecond), $"seed {seed}, tick {i}");
                }
            }
        }

        [Test]
        public void ADummy_StaysOnTheFloor()
        {
            _fight = Fight.Practice(_isoldeData);
            _fight.FillPower();
            for (var i = 0; i < 200 && _fight.Distance > Close; i++) _fight.Tick(Hold(Forward));
            Press(Heavy | Forward);
            Assert.That(Marrow.Height, Is.Zero);
            Assert.That(Marrow.TotalDamage, Is.EqualTo(11));
        }

        [Test]
        public void OneHit_CannotLaunchAndThrowDown()
        {
            var box = new HitBox(900, 0, 1000, 100);
            var hit = new MoveHit(box, 5, 0, 5, 0, 20, 10, 100, 1, knockdown: 64, launch: 80);
            Assert.Throws<ArgumentException>(() => new MoveData(
                "both", "Both", Heavy, MoveDirection.Any, null, new MoveFrames(5, 3, 10), hit, 0));
        }

        private Fight Beaten()
        {
            var fight = Fight.Duel(_isoldeData, _marrowData);
            typeof(FighterState).GetProperty(nameof(FighterState.Health)).SetValue(fight.Opponent, 5);
            return fight;
        }

        private void LaunchUpClose()
        {
            WalkTo(Close);
            Press(Heavy | Forward);
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Airborne));
        }

        private void WalkTo(int distance)
        {
            for (var i = 0; i < 200 && _fight.Distance > distance; i++) _fight.Tick(Hold(Forward));
            // Long enough that walking is not taken for the start of a dash.
            for (var i = 0; i < 26; i++) Tick();
        }

        /// <summary>Presses, and waits until the strike has landed.</summary>
        private void Press(FighterButtons press)
        {
            var hits = Marrow.ComboHits;
            Tick(press);
            Until(() => Marrow.ComboHits > hits || Isolde.Action == FighterAction.Finisher);
        }

        private void Until(Func<bool> isSo)
        {
            for (var i = 0; i < 300; i++)
            {
                if (isSo()) return;
                Tick();
            }

            Assert.Fail("It never happened.");
        }

        private void Tick(FighterButtons press = None) =>
            _fight.Tick(new FighterInput(press, press & FighterButtons.Attacks));

        private static FighterInput Hold(FighterButtons button) => new FighterInput(button, None);

        private bool Happened(CombatEventKind kind) => _fight.Events.Any(happened => happened.Kind == kind);

        private bool Landed(string move) =>
            _fight.Events.Any(happened => happened.Kind == CombatEventKind.HitLanded && happened.Move.Id == move);

        private static FighterData Load(string file) => FighterFile.Parse(
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text);
    }
}
