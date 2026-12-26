using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>How somebody in the air looks: which clip, at which moment, and how high in a finisher.</summary>
    public sealed class AirViewTests
    {
        private const int Close = 900;
        private const float Tick = 1f / CombatClock.TicksPerSecond;
        private Fight _fight;
        private Reactions _reactions;

        private FighterState Marrow => _fight.Opponent;

        [SetUp]
        public void SetUp()
        {
            _fight = Fight.Duel(Load("isolde-kray"), Load("marrow-quill"));
            _reactions = AssetDatabase.LoadAssetAtPath<Reactions>("Assets/Threnos/Models/Marrow/Reactions/Reactions.asset");
        }

        [Test]
        public void EveryClipOfAFlight_IsThere() => Assert.That(_reactions.Clips, Has.All.Not.Null);

        [Test]
        public void EveryMoveOfIsolde_HasItsOwnLimb()
        {
            var unknown = PlaceholderPoses.StrikeFor("no such move");
            Assert.That(
                _fight.Fighter.Data.Moves.Where(move => ReferenceEquals(PlaceholderPoses.StrikeFor(move.Id), unknown))
                    .Select(move => move.Id), Is.Empty);
        }

        [Test]
        public void ComingDown_TheClipMeetsTheFloor_OnTheTickCombatDoes_AndGoesOnFromThere()
        {
            var player = new ReactionPlayer(_reactions);
            Launch();
            var last = default(ClipMoment);
            for (var i = 0; Marrow.Action == FighterAction.Airborne; i++)
            {
                Assert.That(i, Is.LessThan(200));
                last = Show(player);
                _fight.Tick(default);
            }

            Assert.That(last.Clip, Is.SameAs(_reactions.AirFall.Clip));
            Assert.That(last.Time, Is.EqualTo(_reactions.AirFall.Peak - Tick).Within(0.001f));

            Assert.That(FallPath.LandsFromAir(Marrow), Is.True);
            Assert.That(FallPath.LandTickOf(Marrow), Is.Zero);
            var landed = Show(player);
            Assert.That(landed.Clip, Is.SameAs(_reactions.AirLand.Clip));
            Assert.That(landed.Time, Is.EqualTo(_reactions.AirLand.Peak).Within(0.001f));

            // They stand up from there, and are done on the last tick on the floor.
            while (Marrow.Action == FighterAction.Down)
            {
                last = Show(player);
                _fight.Tick(default);
            }

            Assert.That(last.Clip, Is.SameAs(_reactions.GetUp));
            Assert.That(last.Time, Is.EqualTo(_reactions.GetUp.length).Within(0.001f));
        }

        [Test]
        public void InTheAir_NoClipRunsBackward_OrPastItsEnd()
        {
            var player = new ReactionPlayer(_reactions);
            Launch();
            var before = default(ClipMoment);
            for (var i = 0; i < 90 && Marrow.Action == FighterAction.Airborne; i++)
            {
                var now = Show(player);
                Assert.That(now.Time, Is.InRange(0f, now.Clip.length + 0.001f));
                if (now.Clip == before.Clip) Assert.That(now.Time, Is.GreaterThanOrEqualTo(before.Time), $"tick {i}");
                before = now;
                _fight.Tick(default);
            }
        }

        [Test]
        public void AFlightOfTheMovesOwn_PeaksInTheFreeze_AndLeavesTheWayDownToTheUsualFall()
        {
            var own = new AnimationClip();
            own.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 0.8f, 1f));
            var made = new Reactions.Flinch { Clip = own, Peak = 0.1f };
            var player = new ReactionPlayer(_reactions);
            Launch();
            var first = Show(player, made: made);
            Assert.That(first.Clip, Is.SameAs(own));
            Assert.That(first.Time, Is.LessThan(made.Peak));
            var last = first;
            while (Marrow.Action == FighterAction.Airborne)
            {
                if (Marrow.Frame == 0 && _fight.HitStop == 1) Assert.That(last.Time, Is.GreaterThanOrEqualTo(made.Peak));
                _fight.Tick(default);
                if (Marrow.Action == FighterAction.Airborne) last = Show(player, made: made);
            }

            Assert.That(last.Clip, Is.SameAs(_reactions.AirFall.Clip));
            Assert.That(last.Time, Is.EqualTo(_reactions.AirFall.Peak - Tick).Within(0.001f));
        }

        [Test]
        public void WithoutAFlightOfItsOwn_AMoveShowsTheUsualOne()
        {
            var player = new ReactionPlayer(_reactions);
            Launch();
            Assert.That(Show(player).Clip, Is.SameAs(_reactions.Launched.Clip));
        }

        [TestCase(FighterButtons.None)]
        [TestCase(FighterButtons.Heavy)]
        public void InTheAir_TheBodyComesUp_AndIsFlatAgainAtTheFloor_WithoutAJump(FighterButtons next)
        {
            var lean = new FlightLean();
            Launch();
            var before = 0f;
            var most = 0f;
            for (var i = 0; i < 300 && Marrow.Action == FighterAction.Airborne; i++)
            {
                lean.Tick(Marrow, Marrow.Frame, _fight.HitStop > 0 ? 0f : 1f);
                Assert.That(lean.Share, Is.EqualTo(before).Within(0.15f), $"tick {i}");
                before = lean.Share;
                most = Mathf.Max(most, before);
                var presses = i % 30 == 0 ? next : FighterButtons.None;
                _fight.Tick(new FighterInput(presses, presses));
            }

            Assert.That(most, Is.GreaterThan(0.9f));
            Assert.That(before, Is.LessThan(0.02f));
        }

        [Test]
        public void TheVictimsClip_RunsWithTheFinisher_AndMeetsTheFloorOnTheLandingTick()
        {
            var victim = new AnimationClip();
            victim.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 10f, 1f));
            var player = new ReactionPlayer(_reactions);
            WalkClose();
            _fight.FillPower();
            _fight.Tick(new FighterInput(FighterButtons.Special, FighterButtons.Special));
            for (var i = 0; i < 40 && Marrow.Action != FighterAction.Caught; i++) _fight.Tick(default);
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Caught));

            var finisher = _fight.Fighter.Data.Finisher;
            while (Marrow.Action == FighterAction.Caught)
            {
                Assert.That(Show(player, victim).Time, Is.EqualTo(_fight.Fighter.Frame * Tick).Within(0.001f));
                _fight.Tick(default);
            }

            while (Marrow.Frame < FallPath.LandTickOf(Marrow)) _fight.Tick(default);
            var lands = Show(player, victim);
            Assert.That(lands.Clip, Is.SameAs(victim));
            Assert.That(lands.Time, Is.EqualTo((finisher.BurstFrame + finisher.SlamTicks) * Tick).Within(0.001f));

            while (FallPath.RiseAt(Marrow.Frame, Marrow.StunTicks) == 0f) _fight.Tick(default);
            Assert.That(Show(player, victim).Clip, Is.SameAs(_reactions.GetUp));
        }

        [Test]
        public void AFinisher_LiftsWithEachBlow_AndLetsThemDownByTheLandingTick()
        {
            const float Lift = 1.3f;
            var finisher = _fight.Fighter.Data.Finisher;
            Assert.That(FinisherLift.At(finisher, finisher.FirstStrike, Lift), Is.Zero);
            var before = 0f;
            for (var strike = 1; strike <= finisher.Strikes; strike++)
            {
                var height = FinisherLift.At(finisher, finisher.FirstStrike + strike * finisher.StrikeGap - 1, Lift);
                Assert.That(height, Is.EqualTo(Lift * strike / finisher.Strikes).Within(0.04f));
                Assert.That(height, Is.GreaterThan(before));
                before = height;
            }

            Assert.That(FinisherLift.At(finisher, finisher.BurstFrame, 0f), Is.Zero, "Turned off by its one value.");
            foreach (var lands in new[] { FallPath.LandTick, FallPath.KnockoutLandTick })
            {
                Assert.That(FinisherLift.Falling(Lift, 0f, lands), Is.EqualTo(Lift));
                Assert.That(FinisherLift.Falling(Lift, lands - 1, lands), Is.InRange(0.01f, 0.2f));
                Assert.That(FinisherLift.Falling(Lift, lands, lands), Is.Zero);
            }
        }

        private ClipMoment Show(ReactionPlayer player, AnimationClip victim = null, Reactions.Flinch made = default)
        {
            Assert.That(player.TryTick(Marrow, _fight.HitStop, Marrow.Frame, false, victim, made, out var moment), Is.True);
            return moment;
        }

        private void Launch()
        {
            WalkClose();
            _fight.Tick(new FighterInput(FighterButtons.Heavy | FighterButtons.Forward, FighterButtons.Heavy));
            for (var i = 0; i < 30 && Marrow.Action != FighterAction.Airborne; i++) _fight.Tick(default);
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Airborne));
        }

        private void WalkClose()
        {
            for (var i = 0; i < 200 && _fight.Distance > Close; i++)
                _fight.Tick(new FighterInput(FighterButtons.Forward, FighterButtons.None));
            // Long enough that walking is not taken for the start of a dash.
            for (var i = 0; i < 26; i++) _fight.Tick(default);
        }

        private static FighterData Load(string file) => FighterFile.Parse(
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text);
    }
}
