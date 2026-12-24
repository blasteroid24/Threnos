using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Tamsin's chain: it pulls whoever it hits, and a cast that misses comes back by itself. Tamsin is the player
    /// here, Marrow the opponent.</summary>
    public sealed class LanternTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const FighterButtons Light = FighterButtons.Light;
        private const FighterButtons Heavy = FighterButtons.Heavy;
        private const FighterButtons Palm = FighterButtons.Palm;
        private const FighterButtons Special = FighterButtons.Special;
        private const FighterButtons Down = FighterButtons.Down;
        private const FighterButtons Forward = FighterButtons.Forward;
        private const FighterButtons Back = FighterButtons.Back;
        private const int PulledTo = 950;
        private const int Closest = 800;

        /// <summary>Half of the arena.</summary>
        private const int Range = 2800;
        private const int LastFrameOut = 26;
        private const int HomeFrame = 46;

        /// <summary>Whole millimeters round, on each axis and on each tick of a slide.</summary>
        private const int Rounding = 6;

        private FighterData _tamsinData;
        private FighterData _marrowData;
        private Fight _fight;

        private FighterState Tamsin => _fight.Fighter;
        private FighterState Marrow => _fight.Opponent;

        [SetUp]
        public void SetUp()
        {
            _tamsinData = Load("tamsin-rook");
            _marrowData = Load("marrow-quill");
            _fight = Fight.Duel(_tamsinData, _marrowData);
        }

        [Test]
        public void File_HoldsWhatThePlanSays()
        {
            Assert.That(_tamsinData.Health, Is.EqualTo(280));
            Assert.That(_tamsinData.FindMove("cast").ReturnTicks, Is.EqualTo(20));
            Assert.That(_tamsinData.FindMove("cast").Hit.Box.Reach, Is.EqualTo(Fight.ArenaRadius), "Half of the arena.");
            Assert.That(_tamsinData.Moves.Count, Is.EqualTo(13));
            Assert.That(_tamsinData.Finisher.Total, Is.EqualTo(218));
            Assert.That(_marrowData.Moves.All(move => move.ReturnTicks == 0), Is.True);
        }

        [Test]
        public void ACast_HitsOnFrameTwentyThree_AndPullsTheTargetIn()
        {
            Assert.That(_fight.Distance, Is.EqualTo(Fight.DuelStartDistance));
            Tick(Palm, Palm);
            var frame = 1;
            for (; !Happened(CombatEventKind.HitLanded); frame++) Tick();

            Assert.That(frame, Is.EqualTo(23));
            Assert.That(Marrow.Health, Is.EqualTo(292));
            var before = _fight.Distance;
            while (Marrow.Action == FighterAction.HitStun)
            {
                Tick();
                Assert.That(_fight.Distance, Is.LessThanOrEqualTo(before), "It never lets go again.");
                before = _fight.Distance;
            }

            Assert.That(_fight.Distance, Is.EqualTo(PulledTo).Within(Rounding));
            Assert.That(Tamsin.Position, Is.EqualTo(new GroundPosition(-Fight.DuelStartDistance / 2, 0)), "Only the target moves.");
        }

        [Test]
        public void ACombo_CanFollowTheCast()
        {
            Tick(Palm, Palm);
            Until(() => Happened(CombatEventKind.HitLanded));
            Until(() => _fight.HitStop == 0 && _fight.Distance < 1100);
            Tick(Light, Light);
            Until(() => Happened(CombatEventKind.HitLanded));
            Assert.That(Marrow.ComboHits, Is.EqualTo(2));
        }

        [Test]
        public void AGuardedCast_PullsNobody_AndBouncesHome()
        {
            Tick(Palm, Palm, Back);
            Until(() => Happened(CombatEventKind.HitBlocked), None, Back);
            var before = _fight.Distance;
            Until(() => Tamsin.Action == FighterAction.Idle);
            Assert.That(_fight.Distance, Is.GreaterThan(before));
            Assert.That(Marrow.Health, Is.EqualTo(299), "It does not hit again on its way back.");
        }

        [TestCase(2920, true)]
        [TestCase(2981, false)]
        public void ACast_ReachesHalfOfTheArena(int distance, bool hits)
        {
            Until(() => _fight.Distance >= distance, None, Back);
            Assert.That(_fight.Distance <= Range + _marrowData.Movement.HurtRadius, Is.EqualTo(hits));
            Tick(Palm, Palm);
            var landed = false;
            while (Tamsin.Action == FighterAction.Attack)
            {
                Tick();
                landed |= Happened(CombatEventKind.HitLanded);
            }

            Assert.That(landed, Is.EqualTo(hits));
        }

        [Test]
        public void AMissedCast_TurnsAroundAtItsRange_AndIsHomeByItself()
        {
            Miss();
            Assert.That(Tamsin.Frame, Is.EqualTo(LastFrameOut + 1));
            var before = Range;
            for (var frame = LastFrameOut + 1; frame <= HomeFrame; frame++)
            {
                Assert.That(Tamsin.LanternComesHome, Is.True);
                var away = Tamsin.Position.DistanceTo(Tamsin.LanternPlace);
                Assert.That(before - away, Is.EqualTo(140).Within(1), "The same way on every tick.");
                before = away;
                Tick();
            }

            Assert.That(before, Is.Zero);
            Assert.That(Tamsin.LanternComesHome, Is.False);
            Assert.That(Tamsin.Action, Is.EqualTo(FighterAction.Attack), "She catches it before she can act again.");
            Until(() => Tamsin.Action == FighterAction.Idle);
            Tick(Palm, Palm);
            Assert.That(Tamsin.Move.Id, Is.EqualTo("cast"), "She can throw again at once.");
        }

        [Test]
        public void TheLantern_NeverFliesOutOfTheArena()
        {
            // Close together in the middle: behind Marrow there is less room than the lantern could fly.
            Until(() => _fight.Distance <= 900, Forward);
            Miss();
            Assert.That(Tamsin.LanternRange, Is.LessThan(Range));
            var turns = Tamsin.Position.MovedAlong(Tamsin.Aim, Tamsin.LanternRange);
            Assert.That(default(GroundPosition).DistanceTo(turns), Is.EqualTo(Fight.ArenaRadius).Within(Rounding));
        }

        [Test]
        public void ComingHome_ItHitsWhoeverStepsBackIntoItsWay_OnceAndPullsThemIn()
        {
            MissAndStepBack();
            var hits = 0;
            while (Tamsin.Action == FighterAction.Attack)
            {
                if (Happened(CombatEventKind.HitLanded)) hits++;
                Tick();
            }

            Assert.That(hits, Is.EqualTo(1));
            Assert.That(Marrow.Health, Is.EqualTo(292));
            Until(() => Marrow.Action == FighterAction.Idle);
            Assert.That(_fight.Distance, Is.EqualTo(PulledTo).Within(Rounding));
        }

        [Test]
        public void ComingHome_ItHitsOnTheTickItArrives()
        {
            MissAndStepBack();
            Until(() => Happened(CombatEventKind.HitLanded));
            // A hit ends its flight, so its place on that frame is counted here.
            var left = Tamsin.LanternRange * (HomeFrame - Tamsin.Frame) / 20;
            Assert.That(Tamsin.Frame, Is.InRange(LastFrameOut + 1, HomeFrame));
            var (ahead, aside) = Tamsin.Position.Locate(Marrow.Position, Tamsin.Aim);
            Assert.That(Mathf.Sqrt((left - ahead) * (left - ahead) + aside * aside), Is.LessThanOrEqualTo(300 + Rounding));
        }

        /// <summary>Marrow lies on the floor while the lantern flies out over him, and gets up in its way back.</summary>
        [Test]
        public void ComingHome_ItMeetsWhoeverGetsUp_AndCanBeGuarded([Values] bool guards)
        {
            Until(() => _fight.Distance <= 1500, Forward);
            Tick(Down | Palm, Palm);
            Until(() => Marrow.Action == FighterAction.Down);
            Until(() => Tamsin.Action == FighterAction.Idle);
            Until(() => Marrow.Frame == Marrow.StunTicks - LastFrameOut);
            var health = Marrow.Health;
            Tick(Palm, Palm);
            Until(() => Happened(guards ? CombatEventKind.HitBlocked : CombatEventKind.HitLanded), None, guards ? Back : None);
            Assert.That(Tamsin.Frame, Is.InRange(LastFrameOut + 1, HomeFrame));
            Assert.That(health - Marrow.Health, Is.EqualTo(guards ? 1 : 8));
            var before = _fight.Distance;
            Until(() => Tamsin.Action == FighterAction.Idle, None, guards ? Back : None);
            Assert.That(_fight.Distance, guards ? Is.GreaterThan(before) : Is.LessThan(before));
        }

        [Test]
        public void ComingHome_ItPassesWhoeverStaysBesideItsWay()
        {
            Miss();
            while (Tamsin.Action == FighterAction.Attack)
            {
                Tick();
                Assert.That(Happened(CombatEventKind.HitLanded), Is.False);
            }
        }

        [Test]
        public void AHitOnTamsin_EndsTheFlight()
        {
            Until(() => _fight.Distance <= 1300, Forward);
            Miss();
            Until(() => Happened(CombatEventKind.HitLanded), None, None, Light);
            Assert.That(Marrow.Health, Is.EqualTo(300));
            Assert.That(Tamsin.LanternComesHome, Is.False);
            Assert.That(Tamsin.LanternPlace, Is.EqualTo(Tamsin.Position));
        }

        [TestCase(None, "cast")]
        [TestCase(Back, "cast")]
        [TestCase(Down, "low-lash")]
        [TestCase(Forward, "iron-uppercut")]
        public void ThePalmButton_StartsItsMoves(FighterButtons held, string move)
        {
            Tick(held | Palm, Palm);
            Assert.That(Tamsin.Move.Id, Is.EqualTo(move));
        }

        [Test]
        public void AMove_CannotEndBeforeWhatItThrowsIsBack()
        {
            var cast = _tamsinData.FindMove("cast");
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new MoveData(
                "late", "Late", Palm, MoveDirection.Any, null, cast.Frames, cast.Hit, 0, returnTicks: cast.Frames.Recovery + 1));
        }

        [Test]
        public void AFlare_BurnsThreeTimes_AndPushesAway()
        {
            _fight.FillPower();
            Until(() => _fight.Distance <= 1300, Forward);
            var before = _fight.Distance;
            Tick(Down | Special, Special);
            Assert.That(Tamsin.Move.Id, Is.EqualTo("flare"));
            Assert.That(Tamsin.Power, Is.EqualTo(75));
            var hits = new System.Collections.Generic.List<int>();
            while (Tamsin.Action == FighterAction.Attack)
            {
                Tick();
                if (Happened(CombatEventKind.HitLanded)) hits.Add(Tamsin.Frame);
            }

            Assert.That(hits, Is.EqualTo(new[] { 17, 21, 25 }));
            Assert.That(Marrow.Health, Is.EqualTo(288));
            Assert.That(_fight.Distance, Is.InRange(before + 550, before + 750));
        }

        [TestCase(1850, true)]
        [TestCase(1950, false)]
        public void AFlare_GoesNoFartherThanTheFlame(int distance, bool hits)
        {
            _fight.FillPower();
            Until(() => _fight.Distance <= distance, Forward);
            Tick(Down | Special, Special);
            Assert.That(LandsBeforeTheMoveEnds(), Is.EqualTo(hits));
        }

        /// <summary>It is a stream now and no ring, so whoever steps out of its line is safe.</summary>
        [Test]
        public void AFlare_MissesWhoSidesteps()
        {
            _fight.FillPower();
            Until(() => _fight.Distance <= 1300, Forward);
            Tick(Down | Special, Special);
            Tick(None, None, None, FighterButtons.SidestepLeft);
            Assert.That(LandsBeforeTheMoveEnds(), Is.False);
        }

        [Test]
        public void AGuardedFlare_LetsThreeThrough()
        {
            _fight.FillPower();
            Until(() => _fight.Distance <= 1300, Forward);
            Tick(Down | Special, Special, Back);
            while (Tamsin.Action == FighterAction.Attack)
            {
                Tick(None, None, Back);
                Assert.That(Happened(CombatEventKind.HitLanded), Is.False);
            }

            Assert.That(Marrow.Health, Is.EqualTo(297));
        }

        [Test]
        public void TheLongHaul_ThrowsTheTargetToTheOtherSide([Values(-1, 0, 1)] int toTheEdge)
        {
            _fight.FillPower();
            Until(() => _fight.Distance <= 1700, Forward);
            if (toTheEdge != 0)
            {
                for (var i = 0; i < 90; i++) Tick(toTheEdge > 0 ? Forward : Back, None, toTheEdge > 0 ? Back : Forward);
                Until(() => _fight.Distance <= 1700, Forward, None);
            }

            var way = Tamsin.Position.To(Marrow.Position).X;
            Tick(Forward | Special, Special);
            Assert.That(Tamsin.Move.Id, Is.EqualTo("long-haul"));
            Until(() => Happened(CombatEventKind.HitLanded));
            Assert.That(Marrow.Health, Is.EqualTo(274));
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Down));
            Assert.That(Tamsin.Position.To(Marrow.Position).X * (long)way, Is.LessThan(0));
            Assert.That(_fight.Distance, Is.EqualTo(1600).Within(Rounding));
            foreach (var side in new[] { Tamsin, Marrow })
                Assert.That(default(GroundPosition).DistanceTo(side.Position), Is.LessThanOrEqualTo(Fight.ArenaRadius + 1));
        }

        private bool LandsBeforeTheMoveEnds()
        {
            var landed = false;
            while (Tamsin.Action == FighterAction.Attack)
            {
                Tick();
                landed |= Happened(CombatEventKind.HitLanded);
            }

            return landed;
        }

        [Test]
        public void TheFinisher_TakesSixty()
        {
            _fight.FillPower();
            Until(() => _fight.Distance <= 900, Forward);
            Tick(Special, Special);
            Until(() => Happened(CombatEventKind.FinisherBurst));
            Assert.That(Marrow.Health, Is.EqualTo(240));
        }

        /// <summary>Whatever is tapped, and from the edge of the arena too, the victim gets a way out.</summary>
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
                for (var tick = 0; tick < 900; tick++)
                {
                    var press = tick % gap != 0 ? None : plan < strikes.Length ? strikes[plan] : strikes[random.Next(strikes.Length)];
                    Tick(press | (plan % 2 == 0 ? Forward : None), press & FighterButtons.Attacks);
                    longest = Mathf.Max(longest, Marrow.ComboHits);
                }
            }

            Assert.That(longest, Is.InRange(2, 9));
        }

        /// <summary>Two people who press anything at all: nobody leaves the arena or stands inside the other, and it is the same
        /// fight every time.</summary>
        [Test]
        public void AnyPresses_KeepBothInTheArena_AndGiveTheSameFightAgain([Values(1, 2, 3)] int seed)
        {
            var random = new System.Random(seed);
            var again = Fight.Duel(_tamsinData, _marrowData);
            var flights = 0;
            for (var tick = 0; tick < 20000; tick++)
            {
                if (tick % 900 == 0)
                {
                    foreach (var fight in new[] { _fight, again })
                    {
                        fight.Reset();
                        fight.FillPowerOfBoth();
                    }
                }

                var (first, second) = (Random(random), Random(random));
                _fight.Tick(first, second);
                again.Tick(first, second);
                Assert.That((again.Fighter.Position, again.Opponent.Position, again.Fighter.Health, again.Opponent.Health),
                    Is.EqualTo((Tamsin.Position, Marrow.Position, Tamsin.Health, Marrow.Health)), $"Tick {tick}");
                Assert.That(_fight.Distance, Is.GreaterThanOrEqualTo(Closest - 2), $"Tick {tick}");
                foreach (var side in new[] { Tamsin, Marrow })
                    Assert.That(default(GroundPosition).DistanceTo(side.Position), Is.LessThanOrEqualTo(Fight.ArenaRadius + 2), $"Tick {tick}");
                if (Tamsin.LanternComesHome) flights++;
            }

            Assert.That(flights, Is.GreaterThan(0));
        }

        private static FighterInput Random(System.Random random)
        {
            var held = random.Next(3) == 0 ? (FighterButtons)random.Next(512) : random.Next(3) == 0 ? Back : Forward;
            return new FighterInput(held, random.Next(12) == 0 ? (FighterButtons)random.Next(512) : None);
        }

        private static FighterData Load(string name) =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{name}.json").text);

        private bool Happened(CombatEventKind kind) => _fight.Events.Any(e => e.Kind == kind);

        /// <summary>Tamsin casts and Marrow steps aside, until the lantern turns around.</summary>
        private void Miss()
        {
            Tick(Palm, Palm);
            Assert.That(Tamsin.Move.Id, Is.EqualTo("cast"));
            for (var i = 0; i < 9; i++) Tick();
            Tick(None, None, None, FighterButtons.SidestepLeft);
            Until(() => Tamsin.LanternComesHome);
        }

        /// <summary>Marrow sidesteps the cast, and at once back into its line.</summary>
        private void MissAndStepBack()
        {
            Until(() => _fight.Distance <= 1300, Forward);
            Tick(Palm, Palm);
            for (var i = 0; i < 9; i++) Tick();
            Tick(None, None, None, FighterButtons.SidestepLeft);
            Until(() => Marrow.Action == FighterAction.Idle);
            Tick(None, None, None, FighterButtons.SidestepRight);
            Until(() => Tamsin.LanternComesHome);
            Assert.That(Marrow.Action, Is.EqualTo(FighterAction.Sidestep));
        }

        private void Until(System.Func<bool> done, FighterButtons tamsin = None, FighterButtons marrow = None, FighterButtons marrowPressed = None)
        {
            for (var i = 0; !done(); i++)
            {
                Assert.That(i, Is.LessThan(400), "It never happened.");
                Tick(tamsin, None, marrow | marrowPressed, marrowPressed);
            }
        }

        private void Tick(
            FighterButtons tamsin = None, FighterButtons pressed = None, FighterButtons marrow = None,
            FighterButtons marrowPressed = None) =>
            _fight.Tick(new FighterInput(tamsin, pressed), new FighterInput(marrow, marrowPressed));
    }
}
