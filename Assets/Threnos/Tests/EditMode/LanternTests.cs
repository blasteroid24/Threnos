using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Tamsin's chain: it pulls whoever it hits, and a cast that misses leaves the lantern on the floor. Tamsin is the
    /// player here, Marrow the opponent.</summary>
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
            Assert.That(_tamsinData.Lantern.Ticks, Is.EqualTo(300));
            Assert.That(_tamsinData.Moves.Count, Is.EqualTo(14));
            Assert.That(_tamsinData.Finisher.Total, Is.EqualTo(218));
            Assert.That(_marrowData.Lantern, Is.Null);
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
            Assert.That(Tamsin.LanternIsPlanted, Is.False);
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
            Assert.That(Tamsin.LanternIsPlanted, Is.False);
        }

        [Test]
        public void AMissedCast_PlantsTheLanternWhereItLands_ForThreeHundredTicks()
        {
            Miss();
            Assert.That(Tamsin.Frame, Is.EqualTo(26), "The last frame on which it could have hit.");
            Assert.That(Tamsin.LanternPlace.X, Is.EqualTo(Tamsin.Position.X + 2400).Within(Rounding));
            for (var i = 0; i < 299; i++) Tick();
            Assert.That(Tamsin.LanternIsPlanted, Is.True);
            Tick();
            Assert.That(Tamsin.LanternIsPlanted, Is.False);
            Assert.That(Tamsin.LanternPlace, Is.EqualTo(Tamsin.Position));
        }

        [Test]
        public void TheLantern_NeverLandsOutsideTheArena()
        {
            Until(() => _fight.Distance <= 900, Forward);
            Miss();
            Assert.That(default(GroundPosition).DistanceTo(Tamsin.LanternPlace), Is.LessThanOrEqualTo(Fight.ArenaRadius + 1));
        }

        [TestCase(None, "cast", "reel")]
        [TestCase(Back, "cast", "reel")]
        [TestCase(Down, "low-lash", "reel")]
        [TestCase(Forward, "iron-uppercut", "iron-uppercut")]
        public void ThePalmButton_DependsOnWhereTheLanternIs(FighterButtons held, string atTheHip, string planted)
        {
            Tick(held | Palm, Palm);
            Assert.That(Tamsin.Move.Id, Is.EqualTo(atTheHip));

            _fight.Reset();
            Miss();
            Until(() => Tamsin.Action == FighterAction.Idle);
            Tick(held | Palm, Palm);
            Assert.That(Tamsin.Move.Id, Is.EqualTo(planted));
        }

        [Test]
        public void AReel_HitsWhoeverStandsOnItsWay_OnFrameSeventeen_AndPullsThemIn()
        {
            MissAndLineUp();
            var health = Marrow.Health;
            Tick(Palm, Palm);
            var frame = 1;
            for (; !Happened(CombatEventKind.HitLanded); frame++) Tick();

            Assert.That(frame, Is.EqualTo(17));
            Assert.That(health - Marrow.Health, Is.EqualTo(10));
            Assert.That(Tamsin.LanternIsPlanted, Is.False, "It has come home.");
            Until(() => Marrow.Action == FighterAction.Idle);
            Assert.That(_fight.Distance, Is.EqualTo(PulledTo).Within(Rounding));
        }

        [Test]
        public void AReel_CanBeGuarded()
        {
            MissAndLineUp();
            Tick(Palm, Palm, Back);
            Until(() => Happened(CombatEventKind.HitBlocked), None, Back);
            Assert.That(Tamsin.LanternIsPlanted, Is.False);
        }

        [Test]
        public void AReel_PassesWhoeverStandsBesideItsWay_AndTheLanternIsHomeAfterIt()
        {
            Miss();
            Until(() => Tamsin.Action == FighterAction.Idle);
            Tick(Palm, Palm);
            for (var frame = 1; frame < 19; frame++)
            {
                Assert.That(Tamsin.LanternIsPlanted, Is.True);
                Tick();
                Assert.That(Happened(CombatEventKind.HitLanded), Is.False);
            }

            Assert.That(Tamsin.LanternIsPlanted, Is.False);
        }

        [Test]
        public void TheLantern_DoesNotGoOutWhileItIsReeled()
        {
            Miss();
            while (Tamsin.LanternTicksLeft > 3) Tick();
            Tick(Palm, Palm);
            Assert.That(Tamsin.Move.Id, Is.EqualTo("reel"));
            for (var i = 0; i < 15; i++) Tick();
            Assert.That(Tamsin.LanternIsPlanted, Is.True);
        }

        [Test]
        public void ACleanHit_SendsTheLanternHome_ButAGuardedOneDoesNot([Values] bool guards)
        {
            Miss();
            Until(() => Tamsin.Action == FighterAction.Idle);
            Until(() => _fight.Distance <= 900, None, Forward);
            Tick(guards ? Back : None, None, Light, Light);
            Until(() => Happened(guards ? CombatEventKind.HitBlocked : CombatEventKind.HitLanded), guards ? Back : None);
            Assert.That(Tamsin.LanternIsPlanted, Is.EqualTo(guards));
        }

        [Test]
        public void ANewRound_StartsWithTheLanternAtTheHip()
        {
            Miss();
            _fight.Reset();
            Assert.That(Tamsin.LanternIsPlanted, Is.False);
        }

        [Test]
        public void AFlare_BurnsAroundThePlantedLantern_AndNotAroundTamsin()
        {
            MissAndLineUp();
            _fight.FillPower();
            // Marrow walks to the lantern, far from Tamsin.
            Until(() => Marrow.Position.DistanceTo(Tamsin.LanternPlace) < 700, None, Back);
            Assert.That(_fight.Distance, Is.GreaterThan(1200 + 180));
            Tick(Down | Special, Special);
            Assert.That(Tamsin.Move.Id, Is.EqualTo("flare"));
            Until(() => Happened(CombatEventKind.HitLanded));
            Assert.That(Tamsin.Frame, Is.EqualTo(17));
            Assert.That(Tamsin.LanternIsPlanted, Is.True);
        }

        [TestCase(1300, true)]
        [TestCase(1450, false)]
        public void AFlare_FromTheHip_ReachesOnlyWhoIsNear(int distance, bool hits)
        {
            _fight.FillPower();
            Until(() => _fight.Distance <= distance, Forward);
            Tick(Down | Special, Special);
            var landed = false;
            while (Tamsin.Action == FighterAction.Attack)
            {
                Tick();
                landed |= Happened(CombatEventKind.HitLanded);
            }

            Assert.That(landed, Is.EqualTo(hits));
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
            Assert.That(_fight.Distance, Is.EqualTo(1200).Within(Rounding));
            foreach (var side in new[] { Tamsin, Marrow })
                Assert.That(default(GroundPosition).DistanceTo(side.Position), Is.LessThanOrEqualTo(Fight.ArenaRadius + 1));
        }

        [Test]
        public void TheFinisher_BringsTheLanternHome_AndTakesSixty()
        {
            Miss();
            _fight.FillPower();
            Until(() => _fight.Distance <= 900, Forward);
            Tick(Special, Special);
            Until(() => Happened(CombatEventKind.FinisherStarted));
            Assert.That(Tamsin.LanternIsPlanted, Is.False);
            Until(() => Happened(CombatEventKind.FinisherBurst));
            Assert.That(Marrow.Health, Is.EqualTo(240));
        }

        [Test]
        public void AMoveThatNeedsALantern_FailsWithoutOne([Values("cast", "reel", "low-lash", "flare")] string id) =>
            Assert.Throws<System.ArgumentException>(() => new FighterData(
                "Test", 100, 100, 0, _tamsinData.Movement, new[] { _tamsinData.FindMove(id) }, null));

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
            var planted = 0;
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
                if (Tamsin.LanternIsPlanted) planted++;
            }

            Assert.That(planted, Is.GreaterThan(0));
        }

        private static FighterInput Random(System.Random random)
        {
            var held = random.Next(3) == 0 ? (FighterButtons)random.Next(512) : random.Next(3) == 0 ? Back : Forward;
            return new FighterInput(held, random.Next(12) == 0 ? (FighterButtons)random.Next(512) : None);
        }

        private static FighterData Load(string name) =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{name}.json").text);

        private bool Happened(CombatEventKind kind) => _fight.Events.Any(e => e.Kind == kind);

        /// <summary>Tamsin casts and Marrow steps aside, until the lantern lands.</summary>
        private void Miss()
        {
            Tick(Palm, Palm);
            Assert.That(Tamsin.Move.Id, Is.EqualTo("cast"));
            Tick();
            Tick(None, None, None, FighterButtons.SidestepLeft);
            Until(() => Tamsin.LanternIsPlanted);
        }

        /// <summary>After a miss Tamsin sidesteps until Marrow stands between her and the lantern.</summary>
        private void MissAndLineUp()
        {
            Miss();
            Until(() => Tamsin.Action == FighterAction.Idle && Marrow.Action == FighterAction.Idle);
            for (var steps = 0; ; steps++)
            {
                var (_, aside) = Tamsin.LanternPlace.Locate(Marrow.Position, Tamsin.LanternPlace.To(Tamsin.Position));
                if (aside < 150) return;

                Assert.That(steps, Is.LessThan(5), "It never lines up.");
                Tick(None, FighterButtons.SidestepRight);
                Until(() => Tamsin.Action == FighterAction.Idle);
            }
        }

        private void Until(System.Func<bool> done, FighterButtons tamsin = None, FighterButtons marrow = None)
        {
            for (var i = 0; !done(); i++)
            {
                Assert.That(i, Is.LessThan(400), "It never happened.");
                Tick(tamsin, None, marrow);
            }
        }

        private void Tick(
            FighterButtons tamsin = None, FighterButtons pressed = None, FighterButtons marrow = None,
            FighterButtons marrowPressed = None) =>
            _fight.Tick(new FighterInput(tamsin, pressed), new FighterInput(marrow, marrowPressed));
    }
}
