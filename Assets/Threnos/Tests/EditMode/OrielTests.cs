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
    /// <summary>Oriel's paper: a decoy that repeats her last strike once, and trading places with it.</summary>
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
        private PaperDecoy Decoy => Oriel.Decoy;

        [SetUp]
        public void SetUp()
        {
            _orielData = Load("oriel-dace");
            _marrowData = Load("marrow-quill");
            _fight = Fight.Duel(_orielData, _marrowData);
        }

        [Test]
        public void Finisher_EndsBehindThem_FromTheTickTheLastCopyIsOver()
        {
            StartFinisher(new GroundPosition(0, 0), new GroundPosition(1000, 0));
            RunToFrame(_orielData.Finisher.CrossFrame - 1);
            Assert.That(_orielData.Finisher.CrossFrame, Is.EqualTo(114));
            Assert.That(Oriel.Position, Is.EqualTo(new GroundPosition(0, 0)), "They stay where they were until then.");

            _fight.Tick(default);

            Assert.That(Marrow.Position, Is.EqualTo(new GroundPosition(1000, 0)));
            Assert.That(Oriel.Position, Is.EqualTo(new GroundPosition(1000 + _orielData.Finisher.Behind, 0)));
        }

        [Test]
        public void Finisher_PushesThemAwayFromWhereSheComesOut()
        {
            StartFinisher(new GroundPosition(0, 0), new GroundPosition(1000, 0));
            RunToFrame(_orielData.Finisher.Total);

            Assert.That(
                Marrow.Position.X, Is.EqualTo(1000 - _orielData.FindMove("thousand-folds").Hit.PushBack).Within(Rounding));
            Assert.That(Marrow.Health, Is.EqualTo(_marrowData.Health - 60));
        }

        [Test]
        public void Finisher_AtTheEdge_EndsWhereItBegan()
        {
            var marrow = new GroundPosition(Fight.ArenaRadius - 100, 0);
            var oriel = new GroundPosition(marrow.X - 1000, 0);
            StartFinisher(oriel, marrow);

            RunToFrame(_orielData.Finisher.BurstFrame);

            Assert.That(Oriel.Position, Is.EqualTo(oriel));
            Assert.That(Marrow.Position, Is.EqualTo(marrow));
        }

        [TestCase("marrow-quill")]
        [TestCase("vesper-lune")]
        [TestCase("tamsin-rook")]
        [TestCase("isolde-kray")]
        [TestCase("bako-thorne")]
        public void Finisher_OfTheOthers_StaysInFront(string file) =>
            Assert.That(Load(file).Finisher.Behind, Is.EqualTo(0));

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
        public void File_HoldsWhatThePlanSays()
        {
            Assert.That(_orielData.Health, Is.EqualTo(260));
            Assert.That(_orielData.Moves.Count, Is.EqualTo(14));
            Assert.That(_orielData.Finisher.Total, Is.EqualTo(218));
            Assert.That(_orielData.Finisher.Strikes, Is.EqualTo(5));
            Assert.That(_orielData.Decoy.Wait, Is.EqualTo(40));
            Assert.That(_orielData.Decoy.Rest, Is.EqualTo(60));
            Assert.That(_orielData.Decoy.Glide, Is.EqualTo(900));
            Assert.That(_orielData.Decoy.Warning, Is.EqualTo(12));
            Assert.That(_orielData.FindMove("fold").Frames.Total, Is.EqualTo(24));
            Assert.That(_orielData.FindMove("swap").Frames.Total, Is.EqualTo(20));
            Assert.That(_orielData.Moves.Where(move => move.IsSpecial).Select(move => move.Cost), Is.EqualTo(new[] { 25, 100 }));
        }

        [Test]
        public void SheHasTheLeastHealthOfAll()
        {
            foreach (var file in Others) Assert.That(Load(file).Health, Is.GreaterThan(_orielData.Health), file);
        }

        [Test]
        public void NobodyElse_FoldsPaper()
        {
            foreach (var file in Others)
            {
                var data = Load(file);
                Assert.That(data.Decoy, Is.Null, file);
                Assert.That(data.Moves.Any(move => move.Effect is MoveEffect.Fold or MoveEffect.Swap), Is.False, file);
            }
        }

        [Test]
        public void AFoldWithoutDecoyData_FailsOnLoad() =>
            Assert.That(() => FighterFile.Parse(Text("oriel-dace").Replace("\"decoy\"", "\"nothing\"")), Throws.ArgumentException);

        [Test]
        public void TheDecoy_StandsOnFrameSeven_WhereSheStood()
        {
            _fight.Tick(Press(Palm));
            Assert.That(Oriel.Move.Id, Is.EqualTo("fold"));
            var place = Oriel.Position;
            while (Oriel.Frame < 6) _fight.Tick(default);
            Assert.That(Decoy.Stands, Is.False);

            _fight.Tick(default);
            Assert.That(Oriel.Frame, Is.EqualTo(7));
            Assert.That(Decoy.Stands, Is.True);
            Assert.That(Decoy.Clock, Is.EqualTo(1));
            Assert.That(Decoy.Place, Is.EqualTo(place));
            Assert.That(Happened(CombatEventKind.DecoyFolded), Is.True);
        }

        [Test]
        public void Folding_TakesHerNineHundredBack_AndTwentyFourTicks()
        {
            WalkTo(Close);
            var before = _fight.Distance;
            var ticks = 1;
            _fight.Tick(Press(Palm));
            for (; Oriel.Action == FighterAction.Attack; ticks++) Wait(ticks);
            Assert.That(ticks, Is.EqualTo(25), "Free on the tick after 24.");
            Assert.That(_fight.Distance - before, Is.EqualTo(900).Within(Rounding));
        }

        [Test]
        public void AGlideAtTheEdge_PushesNobody()
        {
            for (var i = 0; i < 200; i++) _fight.Tick(Hold(Back), default);
            var marrow = Marrow.Position;
            _fight.Tick(Press(Palm));
            Run(40);
            Assert.That(Marrow.Position, Is.EqualTo(marrow));
        }

        [Test]
        public void ItWaitsFortyTicks_ThenBeginsHerLastStrike()
        {
            Strike(Heavy);
            Fold();
            Assert.That(Decoy.Copies.Id, Is.EqualTo("high-kick"));
            var place = Decoy.Place;
            while (Decoy.Clock < 40)
            {
                Assert.That(Decoy.IsStriking, Is.False);
                Assert.That(Decoy.Place, Is.EqualTo(place));
                Assert.That(Decoy.Warns, Is.EqualTo(Decoy.Clock > 28), $"Clock {Decoy.Clock}");
                _fight.Tick(default);
            }

            Assert.That(Decoy.IsStriking, Is.False);
            _fight.Tick(default);
            Assert.That(Decoy.Clock, Is.EqualTo(41));
            Assert.That(Decoy.StrikeFrame, Is.EqualTo(1));
            Assert.That(Decoy.Warns, Is.False);
            Assert.That(Happened(CombatEventKind.DecoyStarted), Is.True);
        }

        [TestCase(Heavy, "high-kick", 53)]
        [TestCase(Light, "quick-hand", 46)]
        [TestCase(Heavy | Down, "low-kick", 50)]
        [TestCase(Heavy | Forward, "push-kick", 55)]
        public void ItHitsAsSoonAsHerOwnStrikeWould(FighterButtons press, string move, int clock)
        {
            Strike(press);
            WalkTo(Close);
            Fold();
            Assert.That(Decoy.Copies.Id, Is.EqualTo(move));
            var clockNow = RunUntil(CombatEventKind.HitLanded);
            Assert.That(clockNow, Is.EqualTo(clock));
            var hit = Find(CombatEventKind.HitLanded);
            Assert.That(hit.IsByDecoy, Is.True);
            Assert.That(hit.By, Is.SameAs(Oriel));
            Assert.That(hit.Move.Id, Is.EqualTo(move));
            Assert.That(hit.Damage, Is.EqualTo(hit.Move.Hit.Damage), "The whole damage of the strike.");
            Assert.That(Decoy.Stands, Is.False, "It crumples on its hit.");
            Assert.That(Happened(CombatEventKind.DecoyCrumpled), Is.True);
        }

        [Test]
        public void ItsHit_StunsLikeHers_ButGivesNoPower_PushesNobody_AndFreezesHalf()
        {
            Strike(Heavy);
            WalkTo(Close);
            Fold();
            while (Decoy.Clock < 52) _fight.Tick(default);
            var power = Oriel.Power;
            var distance = _fight.Distance;
            _fight.Tick(default);
            var kick = _orielData.FindMove("high-kick").Hit;
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.HitStun));
            Assert.That(Marrow.StunTicks, Is.EqualTo(kick.HitStun));
            Assert.That(_fight.HitStop, Is.EqualTo(kick.HitStop / 2));
            Run(20);
            Assert.That(Oriel.Power - power, Is.LessThanOrEqualTo(1), "Only what time gives.");
            Assert.That(_fight.Distance, Is.EqualTo(distance));
        }

        [Test]
        public void AThrowingStrike_StillThrowsDown()
        {
            Strike(Palm | Down);
            WalkTo(Close);
            Fold();
            RunUntil(CombatEventKind.HitLanded);
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Down));
            Assert.That(Marrow.GetsUp, Is.True);
        }

        [Test]
        public void WithoutMeetingAnybody_ItCrumplesAfterItsActiveFrames()
        {
            Strike(Heavy);
            Fold();
            while (Decoy.Stands) _fight.Tick(default);
            Assert.That(Decoy.Clock, Is.EqualTo(40 + 12 + 3 + 1));
            Assert.That(Happened(CombatEventKind.DecoyCrumpled), Is.True);
        }

        [Test]
        public void TheNextOne_NeedsSixtyTicksOfRest()
        {
            Strike(Heavy);
            Fold();
            while (Decoy.Stands) _fight.Tick(default);
            for (var tick = 1; tick < 60; tick++)
            {
                _fight.Tick(default);
                Assert.That(CanFold, Is.False, $"Tick {tick}");
            }

            _fight.Tick(Press(Palm));
            Assert.That(Oriel.Move?.Id, Is.EqualTo("fold"));
        }

        [Test]
        public void APressALittleTooEarly_StillFolds()
        {
            Fold();
            while (Decoy.Stands) _fight.Tick(default);
            while (Decoy.RestLeft > 4) _fight.Tick(default);
            _fight.Tick(Press(Palm));
            Assert.That(Oriel.Action, Is.EqualTo(FighterAction.Idle));
            Run(4);
            Assert.That(Oriel.Move?.Id, Is.EqualTo("fold"));
        }

        [Test]
        public void ItCopiesOnlyTheLastStrike_AndOnlyOnce()
        {
            Strike(Heavy);
            Strike(Light);
            Fold();
            Assert.That(Decoy.Copies.Id, Is.EqualTo("quick-hand"));
            var starts = 0;
            for (var i = 0; i < 200; i++)
            {
                _fight.Tick(default);
                if (Happened(CombatEventKind.DecoyStarted)) starts++;
            }

            Assert.That(starts, Is.EqualTo(1));
        }

        [Test]
        public void ItNeverCopiesASpecial_AFold_OrASwap()
        {
            _fight.FillPower();
            Strike(Heavy);
            Strike(Special | Down);
            Fold();
            Assert.That(Decoy.Copies.Id, Is.EqualTo("high-kick"));
            _fight.Tick(Press(Palm));
            Run(20);
            Assert.That(Oriel.LastStrike.Id, Is.EqualTo("high-kick"));
        }

        [Test]
        public void AStrikeOfHersWhileItWaits_DoesNotChangeWhatItCopies()
        {
            Strike(Heavy);
            Fold();
            Run(18);
            _fight.Tick(Press(Light));
            Assert.That(Oriel.Move.Id, Is.EqualTo("quick-hand"));
            Assert.That(Decoy.Copies.Id, Is.EqualTo("high-kick"));
        }

        [Test]
        public void WithoutAStrikeInThisRound_ItOnlyStandsThere()
        {
            Strike(Heavy);
            _fight.Reset();
            WalkTo(Close);
            Fold();
            Assert.That(Decoy.Copies, Is.Null);
            while (Decoy.Stands)
            {
                Assert.That(Decoy.Warns, Is.False);
                _fight.Tick(default);
                Assert.That(Happened(CombatEventKind.HitLanded), Is.False);
            }

            Assert.That(Decoy.Clock, Is.EqualTo(41));
        }

        [Test]
        public void ItTurnsToTheOpponentOnce_SoAStepAsideDodgesIt()
        {
            Strike(Heavy | Forward);
            WalkTo(Close);
            Fold();
            while (Decoy.Clock < 40) _fight.Tick(default);
            var place = Decoy.Place;
            _fight.Tick(default);
            Assert.That(Decoy.Aim, Is.EqualTo(place.To(Marrow.Position)));
            var aim = Decoy.Aim;
            _fight.Tick(default, Press(FighterButtons.SidestepLeft));
            while (Decoy.Stands)
            {
                Assert.That(Decoy.Aim, Is.EqualTo(aim));
                _fight.Tick(default);
                Assert.That(Happened(CombatEventKind.HitLanded), Is.False);
            }
        }

        [Test]
        public void AStepAsideBeforeItTurns_DoesNotHelp()
        {
            Strike(Heavy);
            WalkTo(Close);
            Fold();
            while (Decoy.Clock < 20) _fight.Tick(default);
            _fight.Tick(default, Press(FighterButtons.SidestepLeft));
            RunUntil(CombatEventKind.HitLanded);
            Assert.That(Find(CombatEventKind.HitLanded).IsByDecoy, Is.True);
        }

        [Test]
        public void AGuardStopsIt_AndItCostsNoHealth()
        {
            Strike(Heavy);
            WalkTo(Close);
            Fold();
            while (Decoy.Clock < 41) _fight.Tick(default);
            var health = Marrow.Health;
            while (!Happened(CombatEventKind.HitBlocked))
            {
                Assert.That(Decoy.Stands, Is.True);
                _fight.Tick(default, Hold(Back));
            }

            Assert.That(Find(CombatEventKind.HitBlocked).IsByDecoy, Is.True);
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.BlockStun));
            Assert.That(Marrow.Health, Is.EqualTo(health));
            Assert.That(Decoy.Stands, Is.False);
        }

        [Test]
        public void HoldingBack_GuardsOnlyWhileItStrikes()
        {
            Strike(Heavy);
            WalkTo(Close);
            Fold();
            while (Decoy.Clock < 40) _fight.Tick(default);
            _fight.Tick(default, Hold(Back));
            Assert.That(Decoy.StrikeFrame, Is.EqualTo(1));
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Guard));

            SetUp();
            WalkTo(Close);
            Fold();
            _fight.Tick(default, Hold(Back));
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.WalkBack));
        }

        [Test]
        public void AJabTearsIt_AndNothingIsHit()
        {
            WalkTo(Close);
            Strike(Heavy | Down);
            WalkTo(Close);
            Fold();
            var health = Oriel.Health;
            _fight.Tick(default, Press(Light));
            while (!Happened(CombatEventKind.DecoyTorn)) Wait(Marrow.Frame);
            Assert.That(Marrow.Frame, Is.EqualTo(_marrowData.FindMove("jab").Frames.FirstActiveFrame));
            Assert.That(Find(CombatEventKind.DecoyTorn).By, Is.SameAs(Oriel));
            Assert.That(Find(CombatEventKind.DecoyTorn).Move.Id, Is.EqualTo("jab"));
            Assert.That(Decoy.Stands, Is.False);
            Assert.That(Decoy.RestLeft, Is.EqualTo(60));
            Assert.That(Marrow.HasHit, Is.False, "The strike goes on.");
            Assert.That(Oriel.Health, Is.EqualTo(health));
        }

        [Test]
        public void AStrikeThroughThePaper_StillHitsHerBehindIt()
        {
            // Torn and hit by the same kick: she has folded, but walked up to the paper again.
            WalkTo(Close);
            Fold();
            ComeBackTo(Close);
            _fight.Tick(default, Press(Heavy));
            var isTorn = false;
            for (var i = 0; !Happened(CombatEventKind.HitLanded); i++)
            {
                Wait(i);
                isTorn |= Happened(CombatEventKind.DecoyTorn);
            }

            Assert.That(isTorn, Is.True);
            Assert.That(Find(CombatEventKind.HitLanded).By, Is.SameAs(Marrow));
        }

        [TestCase("two-stones", FighterButtons.Down)]
        [TestCase("boulder", FighterButtons.Forward)]
        public void ARockTearsIt_AndFliesOn(string move, FighterButtons direction)
        {
            _fight = Fight.Duel(_orielData, Load("bako-thorne"));
            _fight.FillPowerOfBoth();
            Fold();
            _fight.Tick(default, Press(Special | direction));
            Assert.That(Marrow.Move.Id, Is.EqualTo(move));
            for (var i = 0; !Happened(CombatEventKind.DecoyTorn); i++)
            {
                // Without a strike to copy it would be gone before a slow rock arrives.
                SetClock(5);
                Wait(i);
            }

            Assert.That(Marrow.Rocks.Any(rock => rock.IsFlying), Is.True);
            RunUntil(CombatEventKind.HitLanded);
            Assert.That(Find(CombatEventKind.HitLanded).By, Is.SameAs(Marrow));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheLanternTearsIt_OnItsWayOutOrHome(bool onItsWayHome)
        {
            var tamsin = Load("tamsin-rook");
            var cast = tamsin.Moves.First(move => move.ReturnTicks > 0);
            _fight = Fight.Duel(_orielData, tamsin);
            _fight.FillPowerOfBoth();
            Fold();
            // Out of the way herself, or the lantern would stop at her.
            Move(Oriel, new GroundPosition(-1100, 2300));
            var isBack = false;
            Call(Marrow, "StartMove", cast);
            typeof(FighterState).GetProperty(nameof(FighterState.LanternRange)).SetValue(Marrow, 1400);
            Aim(Marrow, new GroundPosition(-1000, 0));
            Put(new GroundPosition(onItsWayHome ? 300 : 0, onItsWayHome ? 4000 : 0));
            for (var i = 0; !Happened(CombatEventKind.DecoyTorn); i++)
            {
                SetClock(5);
                if (onItsWayHome && Marrow.LanternComesHome) Put(new GroundPosition(300, 0));
                isBack = Marrow.LanternComesHome;
                Wait(i);
            }

            Assert.That(isBack || Marrow.LanternComesHome, Is.EqualTo(onItsWayHome));
        }

        [Test]
        public void ACleanHitOnHer_CrumplesIt_AGuardedOneDoesNot([Values] bool guarded)
        {
            Fold();
            ComeBackTo(1000);
            Put(new GroundPosition(0, 2500));
            SetClock(2);
            _fight.Tick(default, Press(Light));
            var kind = guarded ? CombatEventKind.HitBlocked : CombatEventKind.HitLanded;
            for (var i = 0; !Happened(kind); i++)
            {
                Assert.That(i, Is.LessThan(100));
                _fight.Tick(guarded ? Hold(Back) : default);
            }

            Assert.That(Decoy.Stands, Is.EqualTo(guarded));
        }

        [Test]
        public void WhenBothMeetOnTheSameTick_BothCount()
        {
            // His kick reaches the paper on the very tick its own kick reaches him.
            Strike(Heavy);
            WalkTo(Close);
            Fold();
            var kick = _marrowData.FindStarter(Heavy, FighterButtons.None);
            while (Decoy.Clock < 53 - kick.Frames.FirstActiveFrame) _fight.Tick(default);
            _fight.Tick(default, Press(Heavy));
            while (Decoy.Stands) _fight.Tick(default);
            Assert.That(Happened(CombatEventKind.DecoyTorn), Is.True);
            Assert.That(Happened(CombatEventKind.HitLanded), Is.True);
            Assert.That(Find(CombatEventKind.HitLanded).IsByDecoy, Is.True);
        }

        [Test]
        public void Swapping_TradesPlacesOnFrameSix()
        {
            Strike(Heavy);
            Fold();
            Run(18);
            Assert.That(Oriel.Action, Is.EqualTo(FighterAction.Idle));
            var hers = Oriel.Position;
            var its = Decoy.Place;
            var clock = Decoy.Clock;
            _fight.Tick(Press(Palm));
            Assert.That(Oriel.Move.Id, Is.EqualTo("swap"));
            while (Oriel.Frame < 5) _fight.Tick(default);
            Assert.That(Oriel.Position, Is.EqualTo(hers));

            _fight.Tick(default);
            Assert.That(Oriel.Frame, Is.EqualTo(6));
            Assert.That(Oriel.Position, Is.EqualTo(its));
            Assert.That(Decoy.Place, Is.EqualTo(hers));
            Assert.That(Decoy.Clock, Is.EqualTo(clock + 6), "It keeps its clock.");
            Assert.That(Happened(CombatEventKind.DecoySwapped), Is.True);
        }

        [Test]
        public void ASwap_IsOverAfterTwentyTicks()
        {
            Fold();
            Run(18);
            var ticks = 1;
            _fight.Tick(Press(Palm));
            for (; Oriel.Action == FighterAction.Attack; ticks++) Wait(ticks);
            Assert.That(ticks, Is.EqualTo(21));
        }

        [Test]
        public void ASwapWorks_OnlyIfItIsDoneBeforeThePaperStrikes([Values(34, 35, 36, 40, 45)] int clock)
        {
            Strike(Heavy);
            Fold();
            Run(18);
            while (Decoy.Clock < clock) _fight.Tick(default);
            _fight.Tick(Press(Palm));
            // Pressed on the tick after this clock, the trade comes six ticks later, and tick 41 is the first of the strike.
            var isInTime = clock + 6 <= 40;
            Assert.That(Oriel.Move?.Id, Is.EqualTo(isInTime ? "swap" : null));
            Run(20);
            Assert.That(Oriel.Move?.Id, Is.Null, "And it does not turn into a fold.");
        }

        [Test]
        public void IfThePaperIsTornDuringTheSwap_SheStaysWhereSheIs()
        {
            Fold();
            Run(18);
            _fight.Tick(Press(Palm));
            var hers = Oriel.Position;
            Run(2);
            Call(Decoy, "Crumple");
            Run(10);
            Assert.That(Oriel.Position, Is.EqualTo(hers));
        }

        [Test]
        public void SwappingAwayFromAStrike_LeavesItThePaper()
        {
            WalkTo(Close);
            Fold();
            Run(18);
            // She stands close, and her paper is far away.
            Put(Oriel.Position);
            ComeBackTo(Close);
            var frames = _marrowData.FindStarter(Heavy, FighterButtons.None).Frames;
            _fight.Tick(default, Press(Heavy));
            while (Marrow.Frame < frames.Startup - 5) _fight.Tick(default);
            SetClock(5);
            _fight.Tick(Press(Palm));
            var isTorn = false;
            for (var i = 0; i < 20; i++)
            {
                _fight.Tick(default);
                isTorn |= Happened(CombatEventKind.DecoyTorn);
                Assert.That(Happened(CombatEventKind.HitLanded), Is.False);
            }

            Assert.That(isTorn, Is.True);
        }

        [Test]
        public void ASwapOntoTheOpponent_MakesRoom([Values(0, 1, 300)] int beside)
        {
            Fold();
            Run(18);
            Put(new GroundPosition(Marrow.Position.X, Marrow.Position.Z + beside));
            _fight.Tick(Press(Palm));
            Run(6);
            Assert.That(_fight.Distance, Is.GreaterThanOrEqualTo(
                _orielData.Movement.BodyRadius + _marrowData.Movement.BodyRadius - Rounding));
        }

        [Test]
        public void PaperThatSomebodyStandsIn_StillStrikes()
        {
            Strike(Heavy);
            Fold();
            Put(Marrow.Position);
            Run(80);
            Assert.That(Decoy.Stands, Is.False);
        }

        [Test]
        public void AfterACleanHit_SheCanFoldAtOnce_AfterAGuardedOneNot([Values] bool guarded)
        {
            WalkTo(Close);
            _fight.Tick(Press(Heavy));
            var kind = guarded ? CombatEventKind.HitBlocked : CombatEventKind.HitLanded;
            for (var i = 0; !Happened(kind); i++)
            {
                Assert.That(i, Is.LessThan(100));
                _fight.Tick(default, guarded ? Hold(Back) : default);
            }

            while (_fight.HitStop > 0) _fight.Tick(default);
            _fight.Tick(Press(Palm));
            Run(4);
            Assert.That(Oriel.Move.Id, Is.EqualTo(guarded ? "high-kick" : "fold"));
        }

        [Test]
        public void TheCopyCountsInHerCombo_AndTheSameStrikeTwiceStunsHalf()
        {
            Strike(Heavy);
            WalkTo(Close);
            Fold();
            while (Decoy.Clock < 52) _fight.Tick(default);
            // Marrow reels already from her own kick.
            Call(Marrow, "TakeHit", 14);
            Call(Marrow, "StartReaction", FighterAction.HitStun, _orielData.FindMove("high-kick"), 20);
            Call(Oriel, "RememberThrown", _orielData.FindMove("high-kick"), true);
            _fight.Tick(default);
            var kick = _orielData.FindMove("high-kick");
            Assert.That(Marrow.ComboHits, Is.EqualTo(2));
            Assert.That(Find(CombatEventKind.HitLanded).Damage, Is.EqualTo(ComboRules.DamageOf(kick, 1)));
            Assert.That(Marrow.StunTicks, Is.EqualTo(ComboRules.StunOf(kick, 1, true)));
            Assert.That(Marrow.StunTicks, Is.LessThan(ComboRules.StunOf(kick, 1, false)));
        }

        [Test]
        public void StillWaterCatchesTheCopy_AndKeepsItsStrike()
        {
            var vesper = Load("vesper-lune");
            var catching = vesper.Moves.First(move => move.Effect == MoveEffect.Catch);
            _fight = Fight.Duel(_orielData, vesper);
            _fight.FillPowerOfBoth();
            Strike(Heavy);
            WalkTo(Close);
            Fold();
            while (Decoy.Clock < 53 - catching.Frames.FirstActiveFrame) _fight.Tick(default);
            Call(Marrow, "StartMove", catching);
            for (var i = 0; !Happened(CombatEventKind.HitCaught); i++) Wait(i);
            Assert.That(Marrow.Stored, Is.GreaterThan(0));
            Assert.That(Oriel.Action, Is.Not.EqualTo(FighterAction.HitStun), "She is not near enough to reel.");
            Assert.That(Decoy.Stands, Is.False);
        }

        [Test]
        public void AFinisherByEitherSide_CrumplesIt([Values] bool byHer)
        {
            WalkTo(Close);
            Fold();
            ComeBackTo(1100);
            Put(new GroundPosition(0, 2500));
            SetClock(2);
            _fight.FillPowerOfBoth();
            for (var i = 0; !Happened(CombatEventKind.FinisherStarted); i++)
            {
                Assert.That(i, Is.LessThan(60));
                _fight.Tick(byHer ? Press(Special) : default, byHer ? default : Press(Special));
            }

            Assert.That(Decoy.Stands, Is.False);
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
        public void TheEndOfARound_CrumplesIt_AndANewRoundStartsWithout()
        {
            Strike(Heavy);
            Fold();
            Call(_fight, "Settle");
            Assert.That(Decoy.Stands, Is.False);

            _fight.Reset();
            Assert.That(Decoy.RestLeft, Is.Zero);
            Assert.That(Oriel.LastStrike, Is.Null);
        }

        [Test]
        public void ACopyThatStartedInTime_StillCounts()
        {
            Strike(Heavy);
            Fold();
            while (Decoy.Clock < 40) _fight.Tick(default);
            Assert.That(_fight.IsInMove, Is.False);
            _fight.Tick(default);
            Assert.That(_fight.IsInMove, Is.True);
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
                Assert.That(mirror.Opponent.Decoy.Stands, Is.EqualTo(mirror.Fighter.Decoy.Stands));
                Assert.That(mirror.Opponent.Decoy.Clock, Is.EqualTo(mirror.Fighter.Decoy.Clock));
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
                        .Append(' ').Append(fight.Opponent.Health).Append(fight.Fighter.Decoy.Place).Append(fight.Events.Count);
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
                    var decoy = fight.Fighter.Decoy;
                    if (decoy.Stands) Assert.That(decoy.Clock, Is.LessThanOrEqualTo(40 + 13 + 4));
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

        /// <summary>One whole strike, hit or miss, until she is free again.</summary>
        private void Strike(FighterButtons press)
        {
            _fight.Tick(Press(press));
            Assert.That(Oriel.Action, Is.EqualTo(FighterAction.Attack));
            for (var i = 0; Oriel.Action == FighterAction.Attack; i++) Wait(i);
            for (var i = 0; Marrow.Action != FighterAction.Idle; i++) Wait(i);
        }

        /// <summary>To the tick on which the decoy appears.</summary>
        private void Fold()
        {
            _fight.Tick(Press(Palm));
            for (var i = 0; !Decoy.Stands; i++) Wait(i);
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

        /// <summary>To the opponent again after a fold, while the paper stays as new.</summary>
        private void ComeBackTo(int distance)
        {
            Run(18);
            while (_fight.Distance > distance)
            {
                SetClock(5);
                _fight.Tick(Hold(Forward));
            }

            Assert.That(Decoy.Stands, Is.True);
        }

        /// <returns>The decoy's clock on the tick it happened.</returns>
        private int RunUntil(CombatEventKind kind)
        {
            for (var i = 0; !Happened(kind); i++) Wait(i);
            return Decoy.Clock;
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

        private bool CanFold => (bool)typeof(PaperDecoy).GetProperty("CanBeFolded", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Decoy);

        private void Put(GroundPosition place) => typeof(PaperDecoy).GetProperty(nameof(PaperDecoy.Place)).SetValue(Decoy, place);

        private void SetClock(int clock) => typeof(PaperDecoy).GetProperty(nameof(PaperDecoy.Clock)).SetValue(Decoy, clock);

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
