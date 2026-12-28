using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Oriel's paper: a bomb that sticks to whoever it meets, or lies on the floor, and bursts by itself or when she pulls it open.</summary>
    public sealed class OrielTests
    {
        private const FighterButtons Light = FighterButtons.Light;
        private const FighterButtons Heavy = FighterButtons.Heavy;
        private const FighterButtons Palm = FighterButtons.Palm;
        private const FighterButtons Special = FighterButtons.Special;
        private const FighterButtons Down = FighterButtons.Down;
        private const FighterButtons Forward = FighterButtons.Forward;
        private const FighterButtons Back = FighterButtons.Back;
        private const int Close = 950;

        /// <summary>Whole millimeters round, on each axis and on each tick of a slide.</summary>
        private const int Rounding = 8;

        private FighterData _orielData;
        private FighterData _marrowData;
        private Fight _fight;

        /// <summary>Oriel is the player, unless a test says otherwise.</summary>
        private FighterState Oriel => _fight.Fighter;
        private FighterState Marrow => _fight.Opponent;
        private PaperBomb Bomb => Oriel.Bomb;

        [SetUp]
        public void SetUp()
        {
            _orielData = Load("oriel-dace");
            _marrowData = Load("marrow-quill");
            _fight = Fight.Duel(_orielData, _marrowData);
        }

        [Test]
        public void File_HoldsWhatThePlanSays()
        {
            Assert.That(_orielData.Health, Is.EqualTo(270));
            Assert.That(_orielData.Moves.Count, Is.EqualTo(14));
            Assert.That(_orielData.Finisher.Total, Is.EqualTo(218));
            Assert.That(_orielData.Finisher.Strikes, Is.EqualTo(5));
            Assert.That(_orielData.Bomb.Fuse, Is.EqualTo(53));
            Assert.That(_orielData.Bomb.FloorFuse, Is.EqualTo(40));
            Assert.That(_orielData.Bomb.Rest, Is.EqualTo(210));
            Assert.That(_orielData.Bomb.Glide, Is.EqualTo(400));
            Assert.That(_orielData.Bomb.Warning, Is.EqualTo(12));
            Assert.That(_orielData.FindMove("paper-bomb").Frames.Total, Is.EqualTo(38));
            Assert.That(_orielData.FindMove("burst").Frames.Total, Is.EqualTo(24));
            Assert.That(_orielData.FindMove("burst").Hit.Damage, Is.EqualTo(12));
            Assert.That(_orielData.Moves.Where(move => move.IsSpecial).Select(move => move.Cost), Is.EqualTo(new[] { 25, 100 }));
        }

        /// <summary>D195: with weaker strikes and the least health she lost to everybody.</summary>
        [TestCase("quick-hand", 5)]
        [TestCase("back-hand", 8)]
        [TestCase("turning-elbow", 10)]
        [TestCase("high-kick", 18)]
        [TestCase("wheel-kick", 13)]
        [TestCase("push-kick", 13)]
        [TestCase("low-kick", 8)]
        public void HerStrikes_AreAsStrongAsTheOthers(string move, int damage) =>
            Assert.That(_orielData.FindMove(move).Hit.Damage, Is.EqualTo(damage));

        [Test]
        public void SheHasTheLeastHealthOfAll()
        {
            foreach (var file in Others) Assert.That(Load(file).Health, Is.GreaterThan(_orielData.Health), file);
        }

        [Test]
        public void NobodyElse_ThrowsPaper()
        {
            foreach (var file in Others)
            {
                var data = Load(file);
                Assert.That(data.Bomb, Is.Null, file);
                Assert.That(data.Moves.Any(move => move.Effect is MoveEffect.Toss or MoveEffect.Burst), Is.False, file);
            }
        }

        [Test]
        public void AThrowWithoutBombData_FailsOnLoad() =>
            Assert.That(() => FighterFile.Parse(Text("oriel-dace").Replace("\"bomb\"", "\"nothing\"")), Throws.ArgumentException);

        [Test]
        public void ABombWithoutAMoveThatBurstsIt_FailsOnLoad() =>
            Assert.That(() => FighterFile.Parse(Text("oriel-dace").Replace("\"Burst\"", "\"None\"")), Throws.Exception);

        [Test]
        public void SheLetsGoOnFrameFifteen_AndSlidesBack()
        {
            WalkTo(2300);
            var from = Oriel.Position;
            _fight.Tick(Press(Palm));
            Assert.That(Oriel.Move.Id, Is.EqualTo("paper-bomb"));
            RunUntil(CombatEventKind.BombThrown);
            Assert.That(Oriel.Frame, Is.EqualTo(15));
            Assert.That(Bomb.State, Is.EqualTo(BombState.Flying));
            Assert.That(Bomb.Place.DistanceTo(from), Is.EqualTo(PaperBomb.StartAhead));
            for (var i = 0; Oriel.Action == FighterAction.Attack; i++) Wait(i);
            Assert.That(Oriel.Position.DistanceTo(from), Is.EqualTo(400).Within(Rounding));
            Assert.That(Oriel.Power, Is.LessThan(20), "It costs nothing and gives nothing for a throw.");
        }

        [Test]
        public void ItFlies110ATick_AndSticksToTheirBody()
        {
            WalkTo(2000);
            Throw();
            var before = Bomb.Place;
            _fight.Tick(default);
            Assert.That(Bomb.Place.DistanceTo(before), Is.EqualTo(110).Within(1));
            RunUntil(CombatEventKind.BombStuck);
            Assert.That(Bomb.State, Is.EqualTo(BombState.Stuck));
            Assert.That(Bomb.Place, Is.EqualTo(Marrow.Position));
            Assert.That(Marrow.Health, Is.EqualTo(_marrowData.Health), "Sticking does not hurt yet.");
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Idle), "And they are still free.");
        }

        [TestCase(800)]
        [TestCase(950)]
        [TestCase(1500)]
        [TestCase(2400)]
        public void ItSticks_FromUpCloseToItsWholeReach(int distance)
        {
            WalkTo(distance);
            Throw();
            RunUntil(CombatEventKind.BombStuck);
        }

        [Test]
        public void ItBursts53TicksAfterItStuck_AndThrowsThemDown()
        {
            WalkTo(1500);
            Throw();
            RunUntil(CombatEventKind.BombStuck);
            for (var i = 1; i < 53; i++)
            {
                _fight.Tick(default);
                Assert.That(Happened(CombatEventKind.BombBurst), Is.False, $"Tick {i}");
            }

            _fight.Tick(default);
            Assert.That(Happened(CombatEventKind.BombBurst), Is.True);
            var hit = Find(CombatEventKind.HitLanded);
            Assert.That((hit.By, hit.Move.Id, hit.IsByBomb, hit.Damage), Is.EqualTo((Oriel, "burst", true, 12)));
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Down));
            Assert.That(Bomb.IsOut, Is.False);
        }

        [Test]
        public void AStuckBomb_GoesWhereverTheyGo()
        {
            WalkTo(1500);
            Throw();
            RunUntil(CombatEventKind.BombStuck);
            var stuckAt = Marrow.Position;
            for (var i = 0; i < 30; i++)
            {
                _fight.Tick(default, Hold(Back));
                Assert.That(Bomb.Place, Is.EqualTo(Marrow.Position), $"Tick {i}");
            }

            Assert.That(Marrow.Position.DistanceTo(stuckAt), Is.GreaterThan(200));
        }

        [Test]
        public void MeetingNobody_ItLiesOnTheFloor_AndBursts40TicksLater()
        {
            WalkTo(1500);
            Throw();
            Stand(Marrow, new GroundPosition(Oriel.Position.X, 3000));
            RunUntil(CombatEventKind.BombLanded);
            Assert.That(Bomb.State, Is.EqualTo(BombState.Lying));
            Assert.That(Bomb.Flown, Is.EqualTo(2400));
            for (var i = 1; i < 40; i++)
            {
                _fight.Tick(default);
                Assert.That(Bomb.IsOut, Is.True, $"Tick {i}");
            }

            _fight.Tick(default);
            Assert.That(Happened(CombatEventKind.BombBurst), Is.True);
            Assert.That(Happened(CombatEventKind.HitLanded), Is.False);
            Assert.That(Marrow.Health, Is.EqualTo(_marrowData.Health));
        }

        [Test]
        public void OnTheFloor_ItHitsWhoeverIsWithinReach([Values(-20, 20)] int beyond)
        {
            WalkTo(1500);
            Throw();
            Stand(Marrow, new GroundPosition(Oriel.Position.X, 3000));
            RunUntil(CombatEventKind.BombLanded);
            Run(39);
            var reach = _orielData.FindMove("burst").Hit.Box.Reach + _marrowData.Movement.HurtRadius;
            Stand(Marrow, new GroundPosition(Bomb.Place.X, Bomb.Place.Z + reach + beyond));
            _fight.Tick(default);
            Assert.That(Happened(CombatEventKind.BombBurst), Is.True);
            Assert.That(Happened(CombatEventKind.HitLanded), Is.EqualTo(beyond < 0));
        }

        [Test]
        public void AtTheEdge_ItComesToLieInsideTheArena()
        {
            Stand(Marrow, new GroundPosition(0, 0));
            Stand(Oriel, new GroundPosition(Fight.ArenaRadius - 1200, 0));
            Run(2);
            _fight.Tick(Press(Palm));
            Aim(Oriel, new GroundPosition(1000, 0));
            for (var i = 0; !Happened(CombatEventKind.BombLanded); i++)
            {
                if (!Bomb.IsOut) Aim(Oriel, new GroundPosition(1000, 0));
                Wait(i);
            }

            Assert.That(Bomb.Place.DistanceTo(default), Is.LessThanOrEqualTo(Fight.ArenaRadius + Rounding));
        }

        [Test]
        public void ASidestepInTime_LetsItFlyPast()
        {
            WalkTo(1500);
            _fight.Tick(Press(Palm));
            Run(4);
            _fight.Tick(default, Press(FighterButtons.SidestepLeft));
            for (var i = 0; Bomb.State != BombState.Lying; i++)
            {
                Assert.That(Happened(CombatEventKind.BombStuck), Is.False);
                Wait(i);
            }
        }

        [Test]
        public void AGuard_DoesNotKeepItOff_ButStopsTheBurst()
        {
            WalkTo(1500);
            _fight.Tick(Press(Palm), Hold(Back));
            for (var i = 0; !Happened(CombatEventKind.BombStuck); i++)
            {
                Assert.That(i, Is.LessThan(60));
                _fight.Tick(default, Hold(Back));
            }

            for (var i = 0; !Happened(CombatEventKind.BombBurst); i++)
            {
                Assert.That(i, Is.LessThan(60));
                _fight.Tick(default, Hold(Back));
            }

            var guarded = Find(CombatEventKind.HitBlocked);
            Assert.That((guarded.IsByBomb, guarded.Damage), Is.EqualTo((true, 2)));
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.BlockStun));
        }

        [Test]
        public void HoldingBack_GuardsOnlyInItsLastMoments()
        {
            WalkTo(1500);
            Throw();
            RunUntil(CombatEventKind.BombStuck);
            for (var i = 0; !Happened(CombatEventKind.BombBurst); i++)
            {
                Assert.That(i, Is.LessThan(60));
                _fight.Tick(default, Hold(Back));
                var warns = Bomb.FuseLeft <= 12;
                if (Bomb.IsOut) Assert.That(Marrow.Action == FighterAction.Guard, Is.EqualTo(warns), $"{Bomb.FuseLeft} left");
            }
        }

        [Test]
        public void HitBeforeSheLetsGo_ThereIsNoBomb()
        {
            WalkTo(Close);
            _fight.Tick(Press(Palm), default);
            Run(3);
            _fight.Tick(default, Press(Light));
            for (var i = 0; !Happened(CombatEventKind.HitLanded); i++) Wait(i);
            Assert.That(Oriel.Frame, Is.LessThan(15));
            Run(60);
            Assert.That(Bomb.IsOut, Is.False);
            Assert.That(CanThrow, Is.True, "She may try again at once.");
        }

        [Test]
        public void HitAfterSheLetGo_ItBurstsAllTheSame()
        {
            WalkTo(Close);
            Throw();
            RunUntil(CombatEventKind.BombStuck);
            _fight.Tick(default, Press(Heavy));
            for (var i = 0; Oriel.Health == _orielData.Health; i++) Wait(i);
            RunUntil(CombatEventKind.BombBurst);
            Assert.That(Marrow.Health, Is.EqualTo(_marrowData.Health - 12));
        }

        [Test]
        public void PalmAgain_BurstsItOnTheNinthFrame()
        {
            WalkTo(1500);
            Throw();
            RunUntil(CombatEventKind.BombStuck);
            for (var i = 0; Oriel.Action == FighterAction.Attack; i++) Wait(i);
            Assert.That(Bomb.FuseLeft, Is.GreaterThan(20));
            _fight.Tick(Press(Palm));
            Assert.That(Oriel.Move.Id, Is.EqualTo("burst"));
            RunUntil(CombatEventKind.BombBurst);
            Assert.That(Oriel.Frame, Is.EqualTo(9));
            Assert.That(Happened(CombatEventKind.HitLanded), Is.True);
        }

        [Test]
        public void HitWhileSheReachesForIt_TheFuseGoesOn()
        {
            WalkTo(Close);
            Throw();
            RunUntil(CombatEventKind.BombStuck);
            for (var i = 0; Oriel.Action == FighterAction.Attack; i++) Wait(i);
            var left = Bomb.FuseLeft;
            _fight.Tick(Press(Palm));
            Run(2);
            Call(Oriel, "StartReaction", FighterAction.HitStun, _marrowData.Moves[0], 20);
            Run(8);
            Assert.That(Bomb.IsOut, Is.True);
            Assert.That(Bomb.FuseLeft, Is.EqualTo(left - 11));
        }

        [Test]
        public void AGuardAgainstThePull_WorksFromTheFirstFrame()
        {
            WalkTo(1500);
            Throw();
            RunUntil(CombatEventKind.BombStuck);
            for (var i = 0; Oriel.Action == FighterAction.Attack; i++) Wait(i);
            _fight.Tick(Press(Palm), Hold(Back));
            for (var i = 0; !Happened(CombatEventKind.BombBurst); i++)
            {
                Assert.That(i, Is.LessThan(20));
                _fight.Tick(default, Hold(Back));
            }

            Assert.That(Happened(CombatEventKind.HitBlocked), Is.True);
        }

        [Test]
        public void OnlyOneAtATime_AndTheNextNeeds210TicksOfRest()
        {
            WalkTo(1500);
            Throw();
            RunUntil(CombatEventKind.BombBurst);
            Assert.That(Bomb.RestLeft, Is.EqualTo(210));
            var ticks = 0;
            for (; !CanThrow; ticks++)
            {
                Assert.That(ticks, Is.LessThan(300));
                _fight.Tick(ticks % 20 == 0 && ticks < 200 ? Press(Palm) : default);
                Assert.That(Oriel.Move?.Effect, Is.Not.EqualTo(MoveEffect.Toss), $"After {ticks}");
            }

            // The freeze of the burst is not rest.
            Assert.That(ticks, Is.InRange(210, 210 + _orielData.FindMove("burst").Hit.HitStop + 2));
            Run(20);
            _fight.Tick(Press(Palm));
            Assert.That(Oriel.Move.Id, Is.EqualTo("paper-bomb"));
        }

        [Test]
        public void ItWaitsForSomebodyWhoLiesOnTheFloor()
        {
            WalkTo(Close);
            Throw();
            RunUntil(CombatEventKind.BombStuck);
            for (var i = 0; Oriel.Action == FighterAction.Attack; i++) Wait(i);
            var kick = _orielData.Moves.First(move => move.Hit.Knockdown > 0 && move.IsStrike);
            Call(Marrow, "FallDown", kick, 60);
            var left = Bomb.FuseLeft;
            Run(30);
            Assert.That(Bomb.FuseLeft, Is.EqualTo(left), "The fuse stands still.");
            RunUntil(CombatEventKind.BombBurst);
            Assert.That(Happened(CombatEventKind.HitLanded), Is.True, "So it is never wasted on them.");
        }

        [Test]
        public void ItsHitCountsInACombo_AndGivesPower()
        {
            WalkTo(Close);
            Throw();
            RunUntil(CombatEventKind.BombStuck);
            while (Bomb.FuseLeft > 20) _fight.Tick(default);
            var power = Oriel.Power;
            _fight.Tick(Press(Heavy));
            RunUntil(CombatEventKind.BombBurst);
            Assert.That(Oriel.Power, Is.GreaterThan(power));
            Assert.That(Oriel.ComboHits + Marrow.ComboHits, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void StillWaterCatchesTheBurst_AndKeepsIt()
        {
            var vesper = Load("vesper-lune");
            var catching = vesper.Moves.First(move => move.Effect == MoveEffect.Catch);
            _fight = Fight.Duel(_orielData, vesper);
            WalkTo(1500);
            _fight.FillPowerOfBoth();
            Throw();
            RunUntil(CombatEventKind.BombStuck);
            while (Bomb.FuseLeft > catching.Frames.FirstActiveFrame) _fight.Tick(default);
            Call(Marrow, "StartMove", catching);
            for (var i = 0; !Happened(CombatEventKind.HitCaught); i++) Wait(i);
            Assert.That(Marrow.Stored, Is.GreaterThan(0));
            Assert.That(Marrow.Health, Is.EqualTo(vesper.Health));
            Assert.That(Oriel.Action, Is.Not.EqualTo(FighterAction.HitStun), "She is not near enough to reel.");
            Assert.That(Bomb.IsOut, Is.False);
        }

        [Test]
        public void AFinisherByEitherSide_TakesItAway([Values] bool byHer)
        {
            WalkTo(Close);
            Throw();
            Stand(Marrow, new GroundPosition(Marrow.Position.X, 2500));
            RunUntil(CombatEventKind.BombLanded);
            Stand(Marrow, new GroundPosition(Oriel.Position.X + 1000, Oriel.Position.Z));
            for (var i = 0; Oriel.Action == FighterAction.Attack; i++) Wait(i);
            _fight.FillPowerOfBoth();
            for (var i = 0; !Happened(CombatEventKind.FinisherStarted); i++)
            {
                Assert.That(i, Is.LessThan(38));
                _fight.Tick(byHer ? Press(Special) : default, byHer ? default : Press(Special));
            }

            Assert.That(Happened(CombatEventKind.BombLost), Is.True);
            Assert.That(Bomb.IsOut, Is.False);
        }

        private void StartFinisher(GroundPosition oriel, GroundPosition marrow)
        {
            Stand(Oriel, oriel);
            Stand(Marrow, marrow);
            Call(Oriel, "StartMove", _orielData.FindMove("thousand-folds"));
            Call(Oriel, "StartFinisher");
            Call(Marrow, "StartReaction", FighterAction.Caught, _orielData.FindMove("thousand-folds"), 0);
        }

        private void RunToFrame(int frame)
        {
            for (var i = 0; Oriel.Frame < frame; i++) Wait(i);
        }

        [Test]
        public void HerFinisher_StrikesFiveTimes_ThenOnFrame156()
        {
            WalkTo(Close);
            _fight.FillPower();
            _fight.Tick(Press(Special));
            var strikes = new List<int>();
            var burst = 0;
            for (var i = 0; i < 300; i++)
            {
                _fight.Tick(default);
                if (Happened(CombatEventKind.FinisherStrike)) strikes.Add(Oriel.Frame);
                if (Happened(CombatEventKind.FinisherBurst)) burst = Oriel.Frame;
            }

            Assert.That(strikes, Is.EqualTo(new[] { 24, 42, 60, 78, 96 }));
            Assert.That(burst, Is.EqualTo(156));
            Assert.That(_marrowData.Health - Marrow.Health, Is.EqualTo(60));
        }

        [Test]
        public void HerFinisher_LeavesHerWhereSheIs_AndSendsThemFlying()
        {
            StartFinisher(new GroundPosition(0, 0), new GroundPosition(1000, 0));
            RunToFrame(_orielData.Finisher.Total);

            Assert.That(Oriel.Position, Is.EqualTo(new GroundPosition(0, 0)));
            Assert.That(_orielData.FindMove("thousand-folds").Hit.PushBack, Is.EqualTo(1700));
            Assert.That(Marrow.Position.X, Is.EqualTo(2700).Within(Rounding * 2));
        }

        [Test]
        public void HerFinisher_AtTheEdge_KeepsThemInside()
        {
            StartFinisher(new GroundPosition(Fight.ArenaRadius - 1300, 0), new GroundPosition(Fight.ArenaRadius - 300, 0));
            RunToFrame(_orielData.Finisher.Total);
            Assert.That(Marrow.Position.DistanceTo(default), Is.LessThanOrEqualTo(Fight.ArenaRadius + Rounding));
        }

        [Test]
        public void PaperBlades_CutOnFrames16_20_And24()
        {
            WalkTo(1200);
            _fight.FillPower();
            _fight.Tick(Press(Special | Down));
            Assert.That(Oriel.Power, Is.EqualTo(75));
            var frames = new List<int>();
            for (var i = 0; i < 80; i++)
            {
                _fight.Tick(default);
                if (Happened(CombatEventKind.HitLanded)) frames.Add(Oriel.Frame);
            }

            Assert.That(frames, Is.EqualTo(new[] { 16, 20, 24 }));
        }

        [Test]
        public void TheEndOfARound_TakesItAway_AndANewRoundStartsWithout()
        {
            WalkTo(1500);
            Throw();
            Call(_fight, "Settle");
            Assert.That(Bomb.IsOut, Is.False);

            _fight.Reset();
            Assert.That(Bomb.RestLeft, Is.Zero);
            Assert.That(CanThrow, Is.True);
        }

        [Test]
        public void ABombThatIsOut_StillCountsWhenTheTimeIsUp()
        {
            WalkTo(1500);
            Throw();
            for (var i = 0; Oriel.Action == FighterAction.Attack; i++) Wait(i);
            Assert.That(Bomb.IsOut, Is.True);
            Assert.That(_fight.IsInMove, Is.True);
            RunUntil(CombatEventKind.BombBurst);
            for (var i = 0; _fight.HitStop > 0; i++) Wait(i);
            Assert.That(_fight.IsInMove, Is.False);
        }

        [Test]
        public void BothSidesPlayTheSame()
        {
            var mirror = Fight.Duel(_orielData, _orielData);
            for (var tick = 0; tick < 3000; tick++)
            {
                var input = Script(tick);
                mirror.Tick(input, input);
                Assert.That(mirror.Opponent.Position.X, Is.EqualTo(-mirror.Fighter.Position.X).Within(1), $"Tick {tick}");
                Assert.That(mirror.Opponent.Health, Is.EqualTo(mirror.Fighter.Health));
                Assert.That(mirror.Opponent.Bomb.State, Is.EqualTo(mirror.Fighter.Bomb.State));
                Assert.That(mirror.Opponent.Bomb.FuseLeft, Is.EqualTo(mirror.Fighter.Bomb.FuseLeft));
            }
        }

        [Test]
        public void TheSameInputs_GiveTheSameFight()
        {
            string Play()
            {
                var fight = Fight.Duel(_orielData, _marrowData);
                var random = new System.Random(7);
                var all = new System.Text.StringBuilder();
                for (var tick = 0; tick < 6000; tick++)
                {
                    if (tick % 1500 == 0) fight.FillPowerOfBoth();
                    fight.Tick(Any(random), Any(random));
                    all.Append(fight.Fighter.Position).Append(fight.Opponent.Position).Append(fight.Fighter.Health)
                        .Append(' ').Append(fight.Opponent.Health).Append(fight.Fighter.Bomb.Place).Append(fight.Events.Count);
                }

                return all.ToString();
            }

            Assert.That(Play(), Is.EqualTo(Play()));
        }

        [Test]
        public void AnythingPressedAtAnyTime_NeverBreaksTheFight()
        {
            var files = Others.Append("oriel-dace").ToArray();
            for (var seed = 0; seed < 60; seed++)
            {
                var random = new System.Random(seed);
                var fight = Fight.Duel(_orielData, Load(files[seed % files.Length]));
                var least = fight.Fighter.Data.Movement.BodyRadius + fight.Opponent.Data.Movement.BodyRadius;
                for (var tick = 0; tick < 3000; tick++)
                {
                    if (tick % 300 == 0) fight.FillPowerOfBoth();
                    fight.Tick(Any(random), Any(random));
                    Assert.That(fight.Distance, Is.GreaterThanOrEqualTo(least - Rounding), $"Seed {seed}, tick {tick}");
                    var bomb = fight.Fighter.Bomb;
                    Assert.That(bomb.FuseLeft, Is.InRange(0, 53));
                    Assert.That(bomb.Place.DistanceTo(default), Is.LessThanOrEqualTo(Fight.ArenaRadius + Rounding), $"Seed {seed}, tick {tick}");
                    if (fight.Fighter.Health == 0 || fight.Opponent.Health == 0) fight.Reset();
                }
            }
        }

        private static readonly string[] Others = { "marrow-quill", "vesper-lune", "tamsin-rook", "bako-thorne", "isolde-kray" };

        private static FighterInput Any(System.Random random)
        {
            var directions = new[] { FighterButtons.None, Forward, Back, Down };
            var presses = new[]
            {
                Light, Heavy, Palm, Palm, Palm, Special, FighterButtons.DashForward, FighterButtons.DashBack,
                FighterButtons.SidestepLeft, FighterButtons.SidestepRight,
            };
            var held = directions[random.Next(directions.Length)];
            return random.Next(5) == 0 ? Press(held | presses[random.Next(presses.Length)]) : Hold(held);
        }

        private static FighterInput Script(int tick) => (tick % 240) switch
        {
            0 => Press(Heavy),
            40 => Press(Palm),
            70 => Press(Palm),
            110 => Press(Light),
            < 40 => Hold(Forward),
            _ => default,
        };

        /// <summary>To the tick on which the bomb leaves her hand.</summary>
        private void Throw()
        {
            _fight.Tick(Press(Palm));
            RunUntil(CombatEventKind.BombThrown);
        }

        private void WalkTo(int distance)
        {
            for (var i = 0; _fight.Distance > distance; i++)
            {
                Assert.That(i, Is.LessThan(300));
                _fight.Tick(Hold(Forward));
            }

            for (var i = 0; i < 30; i++) _fight.Tick(default);
        }

        private void RunUntil(CombatEventKind kind)
        {
            for (var i = 0; !Happened(kind); i++) Wait(i);
        }

        /// <summary>One more tick of something that has to end.</summary>
        private void Wait(int soFar)
        {
            Assert.That(soFar, Is.LessThan(300), "It never happened.");
            _fight.Tick(default);
        }

        private void Run(int ticks)
        {
            for (var i = 0; i < ticks; i++) _fight.Tick(default);
        }

        private bool CanThrow => (bool)typeof(PaperBomb).GetProperty("CanBeThrown", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Bomb);

        private static void Move(FighterState side, GroundPosition place) =>
            typeof(FighterState).GetProperty(nameof(FighterState.Position)).SetValue(side, place);

        /// <summary>Like <see cref="Move"/>, for a tick on which nobody decides where to go, as in a finisher.</summary>
        private static void Stand(FighterState side, GroundPosition place)
        {
            Move(side, place);
            typeof(FighterState).GetProperty("Next", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(side, place);
        }

        private static void Aim(FighterState side, GroundPosition aim) =>
            typeof(FighterState).GetProperty(nameof(FighterState.Aim)).SetValue(side, aim);

        /// <summary>What only the fight itself can do.</summary>
        private static void Call(object target, string method, params object[] with) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, with);

        private bool Happened(CombatEventKind kind)
        {
            for (var i = 0; i < _fight.Events.Count; i++)
                if (_fight.Events[i].Kind == kind) return true;
            return false;
        }

        private CombatEvent Find(CombatEventKind kind) => _fight.Events.First(what => what.Kind == kind);

        private static FighterInput Press(FighterButtons buttons) =>
            new FighterInput(buttons, buttons & ~FighterButtons.Directions);

        private static FighterInput Hold(FighterButtons buttons) => new FighterInput(buttons, FighterButtons.None);

        private static FighterData Load(string file) => FighterFile.Parse(Text(file));

        private static string Text(string file) =>
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text;
    }
}
