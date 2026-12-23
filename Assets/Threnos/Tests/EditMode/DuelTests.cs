using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Two real fighters: being hit, blocking, dodging, trading and falling.</summary>
    public sealed class DuelTests
    {
        private const int Close = 900;
        private const int Closest = 800;

        private Fight _fight;

        private FighterState Player => _fight.Fighter;
        private FighterState Opponent => _fight.Opponent;

        [SetUp]
        public void SetUp() => _fight = NewFight();

        [TestCase(FighterButtons.Light, "jab")]
        [TestCase(FighterButtons.Heavy, "spinning-back-kick")]
        [TestCase(FighterButtons.Palm, "palm")]
        [TestCase(FighterButtons.Down | FighterButtons.Heavy, "low-kick")]
        [TestCase(FighterButtons.Forward | FighterButtons.Heavy, "knee")]
        public void CleanHit_StunsForExactlyItsTicks_AndPushesBack(FighterButtons press, string id)
        {
            WalkTo(Close);
            var hit = Player.Data.FindMove(id).Hit;
            StartAndLand(press);
            var before = _fight.Distance;
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.HitStun));
            Assert.That(Opponent.Health, Is.EqualTo(200 - hit.Damage));

            // Holding guard the whole time shows the first tick on which the opponent can act.
            Tick(default, FighterButtons.Guard, hit.HitStop + hit.HitStun);
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.HitStun));
            Tick(default, FighterButtons.Guard, 1);
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.Guard));
            Assert.That(_fight.Distance, Is.EqualTo(before + hit.PushBack).Within(3));
        }

        [TestCase(FighterButtons.Light, "jab")]
        [TestCase(FighterButtons.Heavy, "spinning-back-kick")]
        [TestCase(FighterButtons.Palm, "palm")]
        public void Guard_LetsOnlyTheBlockDamageThrough_AndPushesHalfAsFar(FighterButtons press, string id)
        {
            WalkTo(Close);
            var hit = Player.Data.FindMove(id).Hit;
            var power = Player.Power;
            Tick(press, press, FighterButtons.Guard);
            Until(() => Happened(CombatEventKind.HitBlocked), default, FighterButtons.Guard);
            var before = _fight.Distance;

            Assert.That(Opponent.Health, Is.EqualTo(200 - hit.BlockDamage));
            Assert.That(Opponent.Marks, Is.Zero, "A blocked hit leaves no marks.");
            Assert.That(Player.Power - power, Is.InRange(hit.Power / 2, hit.Power / 2 + 1));
            Tick(default, default, hit.HitStop + hit.BlockStun);
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.BlockStun));
            Tick(default, default, 1);
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.Idle));
            Assert.That(_fight.Distance, Is.EqualTo(before + hit.PushBack / 2).Within(3));
        }

        [Test]
        public void Guard_NeverLosesTheLastPointOfHealth()
        {
            WalkTo(Close);
            _fight.HurtFighter(199);
            Tick(FighterButtons.Guard, FighterButtons.None, FighterButtons.Heavy, FighterButtons.Heavy);
            Until(() => Happened(CombatEventKind.HitBlocked), FighterButtons.Guard, default);
            Assert.That(Player.Health, Is.EqualTo(1));
        }

        [Test]
        public void Guard_ThatComesUpAfterTheHit_IsTooLate()
        {
            WalkTo(Close);
            StartAndLand(FighterButtons.Light);
            Tick(default, FighterButtons.Guard, 1);
            Assert.That(Opponent.Health, Is.EqualTo(195));
        }

        // The strings the design lists. If the first hit lands, holding guard must not save anyone from the rest.
        [TestCase("jab,cross,elbow", FighterButtons.Light, FighterButtons.Light, FighterButtons.Light)]
        [TestCase("jab,cross,spinning-back-kick", FighterButtons.Light, FighterButtons.Light, FighterButtons.Heavy)]
        [TestCase("jab,palm", FighterButtons.Light, FighterButtons.Palm)]
        [TestCase("low-kick,palm", FighterButtons.Down | FighterButtons.Heavy, FighterButtons.Palm)]
        [TestCase("knee,palm", FighterButtons.Forward | FighterButtons.Heavy, FighterButtons.Palm)]
        public void Combo_CannotBeBlockedAfterItsFirstHit(string expected, params FighterButtons[] presses)
        {
            WalkTo(Close);
            var landed = new List<string>();
            var next = 1;
            Tick(presses[0], presses[0], FighterButtons.None);
            for (var i = 0; i < 200; i++)
            {
                var press = FighterButtons.None;
                if (next < presses.Length && Player.HasHit && Player.Move.Id == expected.Split(',')[next - 1])
                    press = presses[next];
                var before = Player.Move;
                Tick(press, press, landed.Count > 0 ? FighterButtons.Guard : FighterButtons.None);
                if (press != FighterButtons.None && Player.Move != before) next++;
                landed.AddRange(_fight.Events.Where(e => e.Kind == CombatEventKind.HitLanded).Select(e => e.Move.Id));
                Assert.That(Happened(CombatEventKind.HitBlocked), Is.False, $"Blocked after {string.Join(",", landed)}.");
            }

            Assert.That(string.Join(",", landed), Is.EqualTo(expected));
        }

        [TestCase(FighterButtons.Heavy)]
        [TestCase(FighterButtons.Palm)]
        public void BlockedHeavyMove_CanBePunished(FighterButtons press)
        {
            WalkTo(Close);
            Tick(press, press, FighterButtons.Guard);
            Until(() => Opponent.Action == FighterAction.BlockStun, default, FighterButtons.Guard);
            Until(() => Opponent.Action != FighterAction.BlockStun, default, FighterButtons.Guard);
            Tick(FighterButtons.Guard, FighterButtons.None, FighterButtons.Light, FighterButtons.Light);
            Until(() => _fight.Events.Any(e => e.By == Opponent && e.Kind != CombatEventKind.MoveStarted),
                FighterButtons.Guard, default);
            Assert.That(_fight.Events[0].Kind, Is.EqualTo(CombatEventKind.HitLanded));
        }

        [Test]
        public void Sidestep_DodgesAKick_ThatHitsSomeoneWhoStands()
        {
            WalkTo(Close);
            Tick(FighterButtons.Heavy, FighterButtons.Heavy, FighterButtons.None);
            Tick(default, default, 8);
            Tick(FighterButtons.None, FighterButtons.None, FighterButtons.SidestepLeft, FighterButtons.SidestepLeft);
            Tick(default, default, 50);
            Assert.That(Opponent.Health, Is.EqualTo(200));
        }

        [Test]
        public void HitsOnTheSameTick_HitBoth()
        {
            WalkTo(Close);
            Tick(FighterButtons.Light, FighterButtons.Light, FighterButtons.Light, FighterButtons.Light);
            Until(() => Happened(CombatEventKind.HitLanded), default, default);

            Assert.That(_fight.Events, Has.Count.EqualTo(2));
            Assert.That((Player.Health, Opponent.Health), Is.EqualTo((195, 195)));
            Assert.That((Player.Action, Opponent.Action), Is.EqualTo((FighterAction.HitStun, FighterAction.HitStun)));
        }

        [Test]
        public void LastChords_OnTheSameTick_StopEachOther()
        {
            WalkTo(Close);
            FillBoth();
            Tick(FighterButtons.Special3, FighterButtons.Special3, FighterButtons.Special3, FighterButtons.Special3);
            Until(() => _fight.HitStop > 0, default, default);
            Assert.That((Player.Action, Opponent.Action), Is.EqualTo((FighterAction.BlockStun, FighterAction.BlockStun)));
            Assert.That((Player.Health, Opponent.Health), Is.EqualTo((192, 192)));
        }

        [Test]
        public void LastChord_BeatsANormalHitOnTheSameTick()
        {
            WalkTo(Close);
            _fight.FillPower();
            // Last Chord first hits on frame 13, the low kick too.
            Tick(FighterButtons.Special3, FighterButtons.Special3,
                FighterButtons.Heavy | FighterButtons.Down, FighterButtons.Heavy);
            Until(() => _fight.HitStop > 0, default, default);
            Assert.That((Player.Action, Opponent.Action), Is.EqualTo((FighterAction.Finisher, FighterAction.Caught)));
            Assert.That(Player.Health, Is.EqualTo(200));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LastChord_HoldsWhoeverItHits_AndBothAreFreeOnTheSameTick(bool byPlayer)
        {
            WalkTo(Close);
            FillBoth();
            var attacker = byPlayer ? Player : Opponent;
            var target = attacker.Opponent;
            var press = FighterButtons.Special3;
            if (byPlayer) Tick(press, press, FighterButtons.None);
            else Tick(FighterButtons.None, FighterButtons.None, press, press);
            Until(() => attacker.Action == FighterAction.Finisher, default, default);

            var place = target.Position;
            Until(() => Happened(CombatEventKind.FinisherBurst), FighterButtons.Back, FighterButtons.Back);
            Assert.That(target.Position, Is.EqualTo(place), "Walking away must not work.");
            Assert.That(target.Health, Is.EqualTo(140));
            Assert.That(target.Action, Is.EqualTo(FighterAction.Down));

            Tick(FighterButtons.Guard, FighterButtons.Guard, attacker.Data.Finisher.Ending);
            Assert.That((attacker.Action, target.Action), Is.EqualTo((FighterAction.Finisher, FighterAction.Down)));
            Tick(FighterButtons.Guard, FighterButtons.Guard, 2);
            Assert.That((attacker.Action, target.Action), Is.EqualTo((FighterAction.Guard, FighterAction.Guard)));
        }

        [Test]
        public void LastChord_IsStoppedByAGuard()
        {
            WalkTo(Close);
            _fight.FillPower();
            Tick(FighterButtons.Special3, FighterButtons.Special3, FighterButtons.Guard);
            Until(() => _fight.HitStop > 0, default, FighterButtons.Guard);
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.BlockStun));
            Assert.That(Opponent.Health, Is.EqualTo(192));
            Assert.That(Player.Power, Is.LessThan(10), "It is spent all the same.");
        }

        [Test]
        public void EmptyHealth_FallsForGood_AndCannotBeHitAgain()
        {
            WalkTo(Close);
            _fight.HurtFighter(1000);
            Assert.That(Player.Action, Is.EqualTo(FighterAction.Down));
            Tick(FighterButtons.None, FighterButtons.None, FighterButtons.Light, FighterButtons.Light);
            Tick(FighterButtons.Forward, default, 200);
            Assert.That(Player.Action, Is.EqualTo(FighterAction.Down));
            Assert.That(Player.TotalDamage, Is.Zero);
        }

        [Test]
        public void Marks_AreKeptForEachSide()
        {
            WalkTo(Close);
            FillBoth();
            StartAndLand(FighterButtons.Palm);
            Assert.That((Player.Marks, Opponent.Marks), Is.EqualTo((0, 2)));
        }

        [Test]
        public void HitAtTheEdge_PushesTheAttackerBackInstead()
        {
            Tick(default, FighterButtons.Back, 100);
            Assert.That(default(GroundPosition).DistanceTo(Opponent.Position), Is.EqualTo(Fight.ArenaRadius).Within(2));
            WalkTo(Close);
            StartAndLand(FighterButtons.Heavy);
            var (player, opponent, before) = (Player.Position, Opponent.Position, _fight.Distance);
            Tick(default, default, 60);

            Assert.That(opponent.DistanceTo(Opponent.Position), Is.LessThan(5));
            Assert.That(player.DistanceTo(Player.Position), Is.GreaterThan(400));
            Assert.That(_fight.Distance, Is.EqualTo(before + Player.Data.FindMove("spinning-back-kick").Hit.PushBack).Within(25));
        }

        [Test]
        public void RandomPresses_NeverPutFightersIntoEachOther_OrOutOfTheArena()
        {
            var random = new System.Random(3);
            for (var tick = 0; tick < 40000; tick++)
            {
                if (tick % 900 == 0) _fight.Reset();
                if (tick % 900 == 0) FillBoth();
                _fight.Tick(Random(random), Random(random));
                Assert.That(_fight.Distance, Is.GreaterThanOrEqualTo(Closest - 3), $"Tick {tick}");
                Assert.That(default(GroundPosition).DistanceTo(Player.Position), Is.LessThan(Fight.ArenaRadius + 3));
                Assert.That(default(GroundPosition).DistanceTo(Opponent.Position), Is.LessThan(Fight.ArenaRadius + 3));
            }
        }

        [Test]
        public void SameInputs_GiveTheSameFight()
        {
            var other = NewFight();
            var random = new System.Random(5);
            for (var tick = 0; tick < 10000; tick++)
            {
                var (first, second) = (Random(random), Random(random));
                _fight.Tick(first, second);
                other.Tick(first, second);
                Assert.That(Shape(other.Fighter), Is.EqualTo(Shape(Player)), $"Tick {tick}");
                Assert.That(Shape(other.Opponent), Is.EqualTo(Shape(Opponent)), $"Tick {tick}");
            }

            Assert.That(Player.TotalDamage + Opponent.TotalDamage, Is.Positive);
        }

        /// <summary>Neither side may have an advantage from being the first in the code.</summary>
        [Test]
        public void SwappedInputs_GiveTheSwappedFight()
        {
            var random = new System.Random(8);
            var other = NewFight();
            for (var tick = 0; tick < 20000; tick++)
            {
                if (tick % 600 == 0)
                {
                    _fight.Reset();
                    other.Reset();
                }

                var (first, second) = (Random(random), Random(random));
                _fight.Tick(first, second);
                other.Tick(second, first);
                Assert.That(
                    (other.Opponent.Health, other.Fighter.Health, other.Opponent.Action, other.Fighter.Action),
                    Is.EqualTo((Player.Health, Opponent.Health, Player.Action, Opponent.Action)), $"Tick {tick}");
            }
        }

        private static (GroundPosition, int, int, FighterAction, int) Shape(FighterState side) =>
            (side.Position, side.Health, side.Power, side.Action, side.Frame);

        private static FighterInput Random(System.Random random)
        {
            // Mostly walking in with now and then a press, or they would never meet.
            var held = random.Next(3) == 0 ? (FighterButtons)random.Next(4096) : FighterButtons.Forward;
            return new FighterInput(held, random.Next(12) == 0 ? (FighterButtons)random.Next(4096) : FighterButtons.None);
        }

        private static Fight NewFight()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json");
            var marrow = FighterFile.Parse(file.text);
            return Fight.Duel(marrow, marrow);
        }

        private bool Happened(CombatEventKind kind) => _fight.Events.Any(e => e.Kind == kind);

        /// <summary>The player walks up while the opponent stands.</summary>
        private void WalkTo(int distance)
        {
            while (_fight.Distance > distance) Tick(FighterButtons.Forward, default, 1);
            Tick(default, default, 1);
        }

        private void StartAndLand(FighterButtons press)
        {
            Tick(press, press, FighterButtons.None);
            Until(() => Happened(CombatEventKind.HitLanded), default, default);
        }

        private void FillBoth()
        {
            _fight.FillPowerOfBoth();
        }

        private void Until(System.Func<bool> done, FighterButtons player, FighterButtons opponent)
        {
            for (var i = 0; !done(); i++)
            {
                Assert.That(i, Is.LessThan(400), "It never happened.");
                Tick(player, opponent, 1);
            }
        }

        private void Tick(FighterButtons player, FighterButtons opponent, int times)
        {
            for (var i = 0; i < times; i++)
                _fight.Tick(new FighterInput(player, FighterButtons.None), new FighterInput(opponent, FighterButtons.None));
        }

        private void Tick(FighterButtons held, FighterButtons pressed, FighterButtons opponentHeld,
            FighterButtons opponentPressed = FighterButtons.None) =>
            _fight.Tick(new FighterInput(held, pressed), new FighterInput(opponentHeld, opponentPressed));
    }
}
