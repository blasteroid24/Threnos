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
    /// <summary>Bako's three rules: stone that breaks away, a grab that no guard stops, and rocks that fly by themselves.</summary>
    public sealed class BakoTests
    {
        private const FighterButtons Light = FighterButtons.Light;
        private const FighterButtons Heavy = FighterButtons.Heavy;
        private const FighterButtons Palm = FighterButtons.Palm;
        private const FighterButtons Special = FighterButtons.Special;
        private const FighterButtons Down = FighterButtons.Down;
        private const FighterButtons Forward = FighterButtons.Forward;
        private const FighterButtons Back = FighterButtons.Back;
        private const int Close = 900;

        /// <summary>Whole millimeters round, on each axis and on each tick of a slide.</summary>
        private const int Rounding = 6;

        private FighterData _bakoData;
        private FighterData _marrowData;
        private Fight _fight;

        /// <summary>Bako is the player, unless a test says otherwise.</summary>
        private FighterState Bako => _fight.Fighter;
        private FighterState Marrow => _fight.Opponent;

        [SetUp]
        public void SetUp()
        {
            _bakoData = Load("bako-thorne");
            _marrowData = Load("marrow-quill");
            _fight = Fight.Duel(_bakoData, _marrowData);
        }

        [Test]
        public void File_HoldsWhatThePlanSays()
        {
            Assert.That(_bakoData.Health, Is.EqualTo(280));
            Assert.That(_bakoData.Armor.Health, Is.EqualTo(30));
            Assert.That(_bakoData.Moves.Count, Is.EqualTo(13));
            Assert.That(_bakoData.Finisher.Total, Is.EqualTo(218));
            Assert.That(
                _bakoData.Moves.Where(move => move.Effect == MoveEffect.Grab).Select(move => move.Id),
                Is.EqualTo(new[] { "slam", "over-shoulder" }));
            Assert.That(
                _bakoData.Moves.Where(move => move.FlySpeed > 0).Select(move => move.Id),
                Is.EqualTo(new[] { "two-stones", "boulder" }));
        }

        [Test]
        public void NobodyElse_HasStoneGrabsOrRocks(
            [Values("marrow-quill", "vesper-lune", "tamsin-rook", "isolde-kray")] string file)
        {
            var data = Load(file);
            Assert.That(data.Armor, Is.Null);
            Assert.That(data.Moves.Any(move => move.Effect is MoveEffect.Grab or MoveEffect.Rocks), Is.False);
        }

        [Test]
        public void ShortStrikesReachHim_AsWellAsAnybody()
        {
            // His body needs more room, so more of it has to count as hit, or an elbow would stop just in front of him.
            int GapOf(FighterData data) => data.Movement.BodyRadius - data.Movement.HurtRadius;
            Assert.That(GapOf(_bakoData), Is.LessThanOrEqualTo(GapOf(_marrowData)));
        }

        [Test]
        public void Stone_TakesAQuarterOfACleanHit_AndComesBackInANewRound()
        {
            _fight = Fight.Duel(_marrowData, _bakoData);
            WalkTo(Close);
            _fight.Tick(Press(Heavy));
            for (var i = 0; !Happened(CombatEventKind.HitLanded); i++) Wait(i);
            var bako = _fight.Opponent;
            Assert.That(_fight.Events[_fight.Events.Count - 1].Damage, Is.EqualTo(15), "20 would be the whole kick.");
            Assert.That(bako.Health, Is.EqualTo(265));
            Assert.That(bako.ArmorLeft, Is.EqualTo(25));

            _fight.Reset();
            Assert.That(bako.ArmorLeft, Is.EqualTo(30));
        }

        [TestCase(30, 0)]
        [TestCase(25, 0)]
        [TestCase(24, 1)]
        [TestCase(1, 4)]
        [TestCase(0, 5)]
        public void APartIsLost_WhenAllOfItIsUsedUp(int left, int lost)
        {
            SetArmor(Bako, left);
            Assert.That(Bako.ArmorPartsLost, Is.EqualTo(lost));
            Assert.That(Bako.IsBare, Is.EqualTo(left == 0));
        }

        [Test]
        public void ABrokenPart_IsReportedRightAfterTheHit_ByHim()
        {
            _fight = Fight.Duel(_marrowData, _bakoData);
            var broken = new List<int>();
            WalkTo(Close);
            for (var tick = 0; tick < 1200 && broken.Count < 3; tick++)
            {
                _fight.Tick(tick % 60 == 0 ? Press(Heavy) : default);
                for (var i = 0; i < _fight.Events.Count; i++)
                {
                    var happened = _fight.Events[i];
                    if (happened.Kind != CombatEventKind.ArmorBroken) continue;

                    Assert.That(happened.By, Is.SameAs(_fight.Opponent));
                    Assert.That(_fight.Events[i - 1].Kind, Is.EqualTo(CombatEventKind.HitLanded).Or.EqualTo(CombatEventKind.ArmorBroken));
                    broken.Add(happened.Index);
                }
            }

            Assert.That(broken, Is.EqualTo(new[] { 0, 1, 2 }));
        }

        [Test]
        public void HitsPushHimHalfAsFar_WhileStoneIsLeft()
        {
            var push = _marrowData.FindMove("spinning-back-kick").Hit.PushBack;
            Assert.That(PushedByAKick(armor: 30), Is.EqualTo(push / 2).Within(Rounding));
            Assert.That(PushedByAKick(armor: 0), Is.EqualTo(push).Within(Rounding));

            int PushedByAKick(int armor)
            {
                _fight = Fight.Duel(_marrowData, _bakoData);
                SetArmor(_fight.Opponent, armor);
                WalkTo(Close);
                _fight.Tick(Press(Heavy));
                for (var i = 0; !Happened(CombatEventKind.HitLanded); i++) Wait(i);
                var before = _fight.Distance;
                Run(40);
                return _fight.Distance - before;
            }
        }

        [Test]
        public void EachLostPart_MakesHimWalkFaster()
        {
            Assert.That(WalkedInOneTick(), Is.EqualTo(42).Within(1));
            SetUp();
            Strip(Bako);
            Assert.That(WalkedInOneTick(), Is.EqualTo(62).Within(1), "Faster than Marrow's 58.");
        }

        [Test]
        public void Bare_HisStrikesHitTwoFramesSooner_AndGoAsFar()
        {
            var (ticks, way) = TicksUntilHit("boot", Heavy);
            Strip(Bako);
            _fight.Reset();
            Strip(Bako);
            var (bareTicks, bareWay) = TicksUntilHit("boot", Heavy);
            Assert.That(ticks, Is.EqualTo(18));
            Assert.That(bareTicks, Is.EqualTo(16));
            Assert.That(bareWay, Is.EqualTo(way).Within(Rounding));
        }

        [Test]
        public void Bare_GrabsAndSpecialsStayTheSame()
        {
            Strip(Bako);
            WalkTo(Close);
            _fight.Tick(Press(Palm));
            Assert.That(Bako.Move.Id, Is.EqualTo("slam"));
            Assert.That(Bako.Frame, Is.EqualTo(1));
        }

        [Test]
        public void TheSlam_BeatsAGuard_AndThrowsDownInFrontOfHim()
        {
            WalkTo(Close);
            _fight.Tick(Press(Palm), Hold(Back));
            for (var i = 0; !Happened(CombatEventKind.HitLanded); i++)
            {
                Assert.That(i, Is.LessThan(20));
                _fight.Tick(default, Hold(Back));
            }

            Assert.That(Bako.Frame, Is.EqualTo(14));
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Down));
            Assert.That(Marrow.StunTicks, Is.EqualTo(72));
            Assert.That(Marrow.Health, Is.EqualTo(300 - 24));
            Run(60);
            Assert.That(_fight.Distance, Is.EqualTo(1100).Within(Rounding));
        }

        [Test]
        public void OverTheShoulder_ChangesSides()
        {
            WalkTo(Close);
            var side = Bako.Position.To(Marrow.Position).X;
            _fight.Tick(Press(Palm | Forward), Hold(Back));
            for (var i = 0; !Happened(CombatEventKind.HitLanded); i++) Wait(i);
            Assert.That(Bako.Position.To(Marrow.Position).X * side, Is.LessThan(0));
            Assert.That(_fight.Distance, Is.EqualTo(1700).Within(Rounding));
        }

        [Test]
        public void NobodyIsGrabbedOutOfAStun(
            [Values(FighterAction.HitStun, FighterAction.BlockStun, FighterAction.Airborne)] FighterAction action)
        {
            WalkTo(Close);
            _fight.Tick(Press(Palm));
            for (var i = 0; i < 20; i++)
            {
                Reel(Marrow, action);
                _fight.Tick(default);
            }

            Assert.That(Bako.Frame, Is.EqualTo(21), "Past its active frames.");
            Assert.That(Marrow.Health, Is.EqualTo(300));
        }

        [Test]
        public void AfterACleanHit_TheGrabWaitsUntilTheStrikeIsOver()
        {
            WalkTo(Close);
            _fight.Tick(Press(Light));
            for (var i = 0; !Happened(CombatEventKind.HitLanded); i++) Wait(i);
            _fight.Tick(Press(Palm));
            for (var i = 0; Bako.Move?.Id == "jab"; i++) Wait(i);
            Assert.That(Bako.Move?.Id, Is.EqualTo("slam"), "The press is not lost.");
            Assert.That(Marrow.Action, Is.Not.EqualTo(FighterAction.Down));
        }

        [Test]
        public void AThrow_IsFinishedBeforeAnythingElse(
            [Values(FighterButtons.DashBack, FighterButtons.Light, FighterButtons.Special)] FighterButtons press)
        {
            _fight.FillPower();
            WalkTo(Close);
            _fight.Tick(Press(Palm));
            for (var i = 0; !Happened(CombatEventKind.HitLanded); i++) Wait(i);
            _fight.Tick(new FighterInput(press, press));
            for (var i = 0; Bako.Frame < Bako.Move.Frames.Total; i++)
            {
                Wait(i);
                Assert.That(Bako.Move?.Id, Is.EqualTo("slam"));
            }
        }

        [Test]
        public void AStrikeOnTheSameTick_BeatsTheGrab()
        {
            WalkTo(Close);
            var slam = _bakoData.FindMove("slam").Frames.FirstActiveFrame;
            var jab = _marrowData.FindMove("jab").Frames.FirstActiveFrame;
            for (var frame = 1; frame <= slam; frame++)
                _fight.Tick(frame == 1 ? Press(Palm) : default, frame == slam - jab + 1 ? Press(Light) : default);
            Assert.That(Bako.Action, Is.EqualTo(FighterAction.HitStun));
            Assert.That(Marrow.Health, Is.EqualTo(300));
        }

        [Test]
        public void ASidestep_LeavesTheGrabEmpty()
        {
            WalkTo(Close);
            _fight.Tick(Press(Palm), Press(FighterButtons.SidestepLeft));
            Run(60);
            Assert.That(Marrow.Health, Is.EqualTo(300));
        }

        [Test]
        public void TwoStones_LeaveOnFrames21And37_AndCrossTheArena()
        {
            _fight.FillPower();
            ThrowStones();
            var frames = new List<int>();
            for (var tick = 0; tick < 70; tick++)
            {
                if (Happened(CombatEventKind.RockThrown)) frames.Add(Bako.Frame);
                _fight.Tick(default);
            }

            Assert.That(frames, Is.EqualTo(new[] { 21, 37 }));
            Assert.That(Marrow.Health, Is.EqualTo(300 - 12), "Two hits of 6.");
            Assert.That(Bako.Power, Is.InRange(75, 80));
        }

        [Test]
        public void ARock_FliesOnWithoutHim_ButNotIntoAnotherRound()
        {
            _fight.FillPower();
            ThrowStones();
            for (var i = 0; !Bako.Rocks[0].IsFlying; i++) Wait(i);
            var flown = Bako.Rocks[0].Flown;
            Reel(Bako, FighterAction.HitStun);
            _fight.Tick(default);
            Assert.That(Bako.Rocks[0].Flown, Is.EqualTo(flown + 140));
            Call(_fight, "Settle");
            Assert.That(Bako.Rocks.Any(rock => rock.IsFlying), Is.False);
        }

        [Test]
        public void HitBeforeHeThrows_ThereIsNoRock()
        {
            _fight.FillPower();
            _fight.Tick(Press(Special | Forward));
            Run(20);
            Reel(Bako, FighterAction.HitStun);
            Run(60);
            Assert.That(Marrow.Health, Is.EqualTo(300));
        }

        [Test]
        public void ARock_IsGuardedByWhoeverHoldsBack()
        {
            _fight.FillPower();
            ThrowStones();
            for (var i = 0; i < 80; i++) _fight.Tick(default, Hold(Back));
            Assert.That(Marrow.Health, Is.EqualTo(300 - 2), "A sliver from each.");
        }

        [Test]
        public void ARock_IsGoneAtTheEdge()
        {
            _fight.FillPower();
            ThrowStones();
            for (var i = 0; !Bako.Rocks[0].IsFlying; i++) Wait(i);
            _fight.Tick(default, Press(FighterButtons.SidestepLeft));
            Run(60);
            Assert.That(Bako.Rocks.Any(rock => rock.IsFlying), Is.False);
        }

        [Test]
        public void TheBoulder_LeavesOnFrame33_AndThrowsDown()
        {
            _fight.FillPower();
            _fight.Tick(Press(Special | Forward));
            for (var i = 0; !Happened(CombatEventKind.RockThrown); i++) Wait(i);
            Assert.That(Bako.Frame, Is.EqualTo(33));
            for (var i = 0; !Happened(CombatEventKind.HitLanded); i++) Wait(i);
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Down));
            Assert.That(Marrow.Health, Is.EqualTo(300 - 28));
        }

        [Test]
        public void ARockInTheAir_FallsWhenAFinisherStarts()
        {
            WalkTo(Close);
            _fight.FillPowerOfBoth();
            ThrowStones();
            var wasFlying = false;
            for (var tick = 2; Marrow.Action != FighterAction.Finisher; tick++)
            {
                Assert.That(tick, Is.LessThan(80));
                wasFlying = Bako.Rocks.Any(rock => rock.IsFlying);
                _fight.Tick(default, tick == 14 ? Press(FighterButtons.SidestepLeft) : tick == 28 ? Press(Special) : default);
            }

            Assert.That(wasFlying, Is.True);
            Assert.That(Bako.Rocks.Any(rock => rock.IsFlying), Is.False);
        }

        [Test]
        public void TheSameInputs_GiveTheSameFight()
        {
            Assert.That(Play(), Is.EqualTo(Play()));

            string Play()
            {
                var echo = MindFile.Parse(Text("opponent-medium"));
                var match = new Match(_bakoData, _marrowData, new OpponentMind(echo, 7));
                var presses = new[] { Light, Heavy, Palm, Special | Down, Special | Forward, Palm | Forward };
                for (var tick = 0; tick < 3000; tick++)
                    match.Tick(tick % 25 == 0 ? Press(presses[tick / 25 % presses.Length]) : Hold(Forward));
                return $"{match.Fight.Fighter.Health} {match.Fight.Opponent.Health} {match.Fight.Fighter.Position} {match.Fight.Fighter.ArmorLeft}";
            }
        }

        [Test]
        public void OnlyGrabbing_DoesNotBeatEcho()
        {
            var echo = MindFile.Parse(Text("opponent-medium"));
            for (var seed = 0; seed < 10; seed++)
            {
                var match = new Match(_bakoData, _marrowData, new OpponentMind(echo, seed));
                for (var tick = 0; match.Phase != MatchPhase.MatchOver; tick++)
                {
                    Assert.That(tick, Is.LessThan(20000));
                    var isNear = match.Fight.Distance < 1150;
                    match.Tick(isNear && tick % 8 == 0 ? Press(Palm) : isNear ? default : Hold(Forward));
                }

                Assert.That(match.Outcome, Is.Not.EqualTo(MatchOutcome.FighterWins), $"Match {seed}");
            }
        }

        private (int Ticks, int Way) TicksUntilHit(string move, FighterButtons button)
        {
            WalkTo(1500);
            var from = Bako.Position;
            _fight.Tick(Press(button));
            Assert.That(Bako.Move.Id, Is.EqualTo(move));
            var ticks = 1;
            for (; Bako.Move.Frames.PhaseAt(Bako.Frame) == MovePhase.Startup; ticks++) _fight.Tick(default);
            return (ticks, from.DistanceTo(Bako.Position));
        }

        private int WalkedInOneTick()
        {
            var before = _fight.Distance;
            _fight.Tick(Hold(Forward));
            return before - _fight.Distance;
        }

        private static void Strip(FighterState side) => SetArmor(side, 0);

        private static void SetArmor(FighterState side, int left) =>
            typeof(FighterState).GetProperty(nameof(FighterState.ArmorLeft)).SetValue(side, left);

        private void Reel(FighterState side, FighterAction action) =>
            Call(side, "StartReaction", action, _marrowData.FindMove("jab"), 10);

        /// <summary>What only the fight itself can do.</summary>
        private static void Call(object target, string method, params object[] with) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, with);

        private void ThrowStones() => _fight.Tick(Press(Special | Down));

        private void WalkTo(int distance)
        {
            for (var i = 0; _fight.Distance > distance; i++)
            {
                Assert.That(i, Is.LessThan(300));
                _fight.Tick(Hold(Forward));
            }

            for (var i = 0; i < 30; i++) _fight.Tick(default);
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

        private bool Happened(CombatEventKind kind)
        {
            for (var i = 0; i < _fight.Events.Count; i++)
                if (_fight.Events[i].Kind == kind) return true;
            return false;
        }

        private static FighterInput Press(FighterButtons buttons) =>
            new FighterInput(buttons, buttons & ~FighterButtons.Directions);

        private static FighterInput Hold(FighterButtons buttons) => new FighterInput(buttons, FighterButtons.None);

        private static FighterData Load(string file) => FighterFile.Parse(Text(file));

        private static string Text(string file) =>
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text;
    }
}
