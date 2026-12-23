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
        [TestCase(FighterButtons.Palm, "uppercut")]
        [TestCase(FighterButtons.Forward | FighterButtons.Palm, "palm")]
        [TestCase(FighterButtons.Down | FighterButtons.Heavy, "low-kick")]
        [TestCase(FighterButtons.Forward | FighterButtons.Heavy, "knee")]
        public void CleanHit_StunsForExactlyItsTicks_AndPushesBack(FighterButtons press, string id)
        {
            WalkTo(Close);
            var hit = Player.Data.FindMove(id).Hit;
            StartAndLand(press);
            var before = _fight.Distance;
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.HitStun));
            Assert.That(Opponent.Health, Is.EqualTo(300 - hit.Damage));

            // Holding back the whole time shows the first tick on which the opponent can act.
            Tick(default, FighterButtons.Back, hit.HitStop + hit.HitStun);
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.HitStun));
            Tick(default, FighterButtons.Back, 1);
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.WalkBack));
            var step = Opponent.Data.Movement.WalkBack;
            Assert.That(_fight.Distance, Is.EqualTo(before + hit.PushBack + step).Within(3));
        }

        [TestCase(FighterButtons.Light, "jab")]
        [TestCase(FighterButtons.Heavy, "spinning-back-kick")]
        [TestCase(FighterButtons.Palm, "uppercut")]
        [TestCase(FighterButtons.Forward | FighterButtons.Palm, "palm")]
        public void Guard_LetsOnlyTheBlockDamageThrough_AndPushesHalfAsFar(FighterButtons press, string id)
        {
            WalkTo(Close);
            var hit = Player.Data.FindMove(id).Hit;
            var power = Player.Power;
            Tick(press, press, FighterButtons.Back);
            Until(() => Happened(CombatEventKind.HitBlocked), default, FighterButtons.Back);
            var before = _fight.Distance;

            Assert.That(Opponent.Health, Is.EqualTo(300 - hit.BlockDamage));
            Assert.That(Opponent.Marks, Is.Zero, "A blocked hit leaves no marks.");
            Assert.That(Player.Power - power, Is.InRange(hit.Power / 2, hit.Power / 2 + 1));
            Tick(default, default, hit.HitStop + hit.BlockStun);
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.BlockStun));
            Tick(default, default, 1);
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.Idle));
            Assert.That(_fight.Distance, Is.EqualTo(before + SlideAfter(hit.PushBack / 2, hit.BlockStun)).Within(3));
        }

        [Test]
        public void HoldingBack_WithNoStrikeComing_WalksBack()
        {
            WalkTo(Close);
            Tick(default, FighterButtons.Back, 10);
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.WalkBack));
            Assert.That(_fight.Distance, Is.EqualTo(Close + 10 * Opponent.Data.Movement.WalkBack).Within(Close - Closest));
        }

        [TestCase(true, FighterButtons.Back)]
        [TestCase(false, FighterButtons.Back)]
        [TestCase(true, FighterButtons.Back | FighterButtons.Down)]
        public void HoldingBack_StandsAndGuards_WhileAStrikeIsOnItsWay_AndWalksOnAfterIt(bool playerAttacks, FighterButtons back)
        {
            WalkTo(Close);
            var target = playerAttacks ? Opponent : Player;
            var jab = FighterButtons.Light;
            if (playerAttacks) Tick(jab, jab, FighterButtons.None);
            else Tick(FighterButtons.None, FighterButtons.None, jab, jab);

            var move = target.Opponent.Move;
            for (var frame = 2; frame <= move.Frames.Startup; frame++)
            {
                Tick(playerAttacks ? default : back, playerAttacks ? back : default, 1);
                Assert.That(target.Action, Is.EqualTo(FighterAction.Guard), $"Frame {frame}");
            }

            var untilFree = 1 + move.Hit.HitStop + move.Hit.BlockStun;
            Tick(playerAttacks ? default : back, playerAttacks ? back : default, untilFree);
            Assert.That(target.Action, Is.EqualTo(FighterAction.BlockStun));
            Tick(playerAttacks ? default : back, playerAttacks ? back : default, 1);
            Assert.That(target.Action, Is.EqualTo(FighterAction.WalkBack));
        }

        [Test]
        public void HoldingBack_DoesNotStop_ForAStrikeFromTooFarAway()
        {
            Tick(FighterButtons.Light, FighterButtons.Light, FighterButtons.Back);
            Tick(default, FighterButtons.Back, 3);
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.WalkBack));
        }

        [Test]
        public void HoldingForwardAndBack_DoesNotGuard()
        {
            WalkTo(Close);
            var both = FighterButtons.Back | FighterButtons.Forward;
            Tick(FighterButtons.Light, FighterButtons.Light, both);
            Until(() => _fight.HitStop > 0, default, both);
            Assert.That(Happened(CombatEventKind.HitLanded), Is.True);
        }

        /// <summary>The guard comes up by itself, so it must never be a moment late, whatever the move and the distance.</summary>
        [Test]
        public void HoldingBack_BlocksEveryStartingMove_FromEveryDistance(
            [Values("jab", "spinning-back-kick", "palm", "low-kick", "knee", "last-chord")] string id)
        {
            var move = Player.Data.FindMove(id);
            var press = move.Button | (move.Direction switch
            {
                MoveDirection.Down => FighterButtons.Down,
                MoveDirection.Forward => FighterButtons.Forward,
                _ => FighterButtons.None,
            });
            var blocked = 0;
            for (var distance = Closest; distance < Fight.DuelStartDistance; distance += 20)
            {
                _fight.Reset();
                WalkTo(distance);
                FillBoth();
                Tick(press, move.Button, FighterButtons.Back);
                for (var i = 0; i < move.Frames.Total; i++)
                {
                    Assert.That(Opponent.Action, Is.Not.EqualTo(FighterAction.HitStun).And.Not.EqualTo(FighterAction.Caught));
                    if (Happened(CombatEventKind.HitBlocked)) blocked++;
                    Tick(default, FighterButtons.Back, 1);
                }
            }

            Assert.That(blocked, Is.GreaterThan(3));
        }

        [Test]
        public void Guard_NeverLosesTheLastPointOfHealth()
        {
            WalkTo(Close);
            _fight.HurtFighter(Player.Health - 1);
            Tick(FighterButtons.Back, FighterButtons.None, FighterButtons.Heavy, FighterButtons.Heavy);
            Until(() => Happened(CombatEventKind.HitBlocked), FighterButtons.Back, default);
            Assert.That(Player.Health, Is.EqualTo(1));
        }

        [Test]
        public void Guard_ThatComesUpAfterTheHit_IsTooLate()
        {
            WalkTo(Close);
            StartAndLand(FighterButtons.Light);
            Tick(default, FighterButtons.Back, 1);
            Assert.That(Opponent.Health, Is.EqualTo(295));
        }

        // The strings the design lists. If the first hit lands, holding back must not save anyone from the rest.
        [TestCase("jab,cross,elbow", FighterButtons.Light, FighterButtons.Light, FighterButtons.Light)]
        [TestCase("jab,cross,spinning-back-kick", FighterButtons.Light, FighterButtons.Light, FighterButtons.Heavy)]
        [TestCase("jab,palm", FighterButtons.Light, FighterButtons.Forward | FighterButtons.Palm)]
        [TestCase("low-kick,palm", FighterButtons.Down | FighterButtons.Heavy, FighterButtons.Forward | FighterButtons.Palm)]
        [TestCase("jab,leg-sweep", FighterButtons.Light, FighterButtons.Down | FighterButtons.Palm)]
        [TestCase("uppercut,rising-elbow,sky-uppercut", FighterButtons.Palm, FighterButtons.Palm, FighterButtons.Palm)]
        [TestCase("knee,palm", FighterButtons.Forward | FighterButtons.Heavy, FighterButtons.Forward | FighterButtons.Palm)]
        public void Combo_CannotBeBlockedAfterItsFirstHit(string expected, params FighterButtons[] presses)
        {
            WalkTo(Close);
            var landed = new List<string>();
            var next = 1;
            var pressedFor = 0;
            Tick(presses[0], presses[0], FighterButtons.None);
            for (var i = 0; i < 200; i++)
            {
                var press = FighterButtons.None;
                if (next < presses.Length && pressedFor < next && Player.HasHit &&
                    Player.Move.Id == expected.Split(',')[next - 1])
                {
                    // Once for each step: every press counts now, so holding it down would be a longer row.
                    press = presses[next];
                    pressedFor = next;
                }

                var before = Player.Move;
                Tick(press, press, landed.Count > 0 ? FighterButtons.Back : FighterButtons.None);
                if (pressedFor == next && Player.Move != before) next++;
                landed.AddRange(_fight.Events.Where(e => e.Kind == CombatEventKind.HitLanded).Select(e => e.Move.Id));
                Assert.That(Happened(CombatEventKind.HitBlocked), Is.False, $"Blocked after {string.Join(",", landed)}.");
            }

            Assert.That(string.Join(",", landed), Is.EqualTo(expected));
        }

        [TestCase(FighterButtons.Heavy)]
        [TestCase(FighterButtons.Forward | FighterButtons.Palm)]
        [TestCase(FighterButtons.Down | FighterButtons.Palm)]
        public void BlockedHeavyMove_CanBePunished(FighterButtons press)
        {
            WalkTo(Close);
            Tick(press, press, FighterButtons.Back);
            Until(() => Opponent.Action == FighterAction.BlockStun, default, FighterButtons.Back);
            Until(() => Opponent.Action != FighterAction.BlockStun, default, FighterButtons.Back);
            Tick(FighterButtons.Back, FighterButtons.None, FighterButtons.Light, FighterButtons.Light);
            Until(() => _fight.Events.Any(e => e.By == Opponent && e.Kind != CombatEventKind.MoveStarted),
                FighterButtons.Back, default);
            Assert.That(_fight.Events[0].Kind, Is.EqualTo(CombatEventKind.HitLanded));
        }

        [Test]
        public void Sidestep_DodgesAKick_ThatHitsSomeoneWhoStands()
        {
            WalkTo(Close);
            Tick(FighterButtons.Heavy, FighterButtons.Heavy, FighterButtons.None);
            Tick(default, default, 5);
            Tick(FighterButtons.None, FighterButtons.None, FighterButtons.SidestepLeft, FighterButtons.SidestepLeft);
            Tick(default, default, 50);
            Assert.That(Opponent.Health, Is.EqualTo(300));
        }

        [Test]
        public void HitsOnTheSameTick_HitBoth()
        {
            WalkTo(Close);
            Tick(FighterButtons.Light, FighterButtons.Light, FighterButtons.Light, FighterButtons.Light);
            Until(() => Happened(CombatEventKind.HitLanded), default, default);

            Assert.That(_fight.Events, Has.Count.EqualTo(2));
            Assert.That((Player.Health, Opponent.Health), Is.EqualTo((295, 295)));
            Assert.That((Player.Action, Opponent.Action), Is.EqualTo((FighterAction.HitStun, FighterAction.HitStun)));
        }

        [Test]
        public void LastChords_OnTheSameTick_StopEachOther()
        {
            WalkTo(Close);
            FillBoth();
            Tick(FighterButtons.Special, FighterButtons.Special, FighterButtons.Special, FighterButtons.Special);
            Until(() => _fight.HitStop > 0, default, default);
            Assert.That((Player.Action, Opponent.Action), Is.EqualTo((FighterAction.BlockStun, FighterAction.BlockStun)));
            Assert.That((Player.Health, Opponent.Health), Is.EqualTo((292, 292)));
        }

        [Test]
        public void LastChord_BeatsANormalHitOnTheSameTick()
        {
            WalkTo(Close);
            _fight.FillPower();
            // Last Chord first hits on frame 13 and the low kick on frame 10, so the kick starts three ticks later.
            Tick(FighterButtons.Special, FighterButtons.Special, FighterButtons.None);
            Tick(default, default, 2);
            Tick(FighterButtons.None, FighterButtons.None,
                FighterButtons.Heavy | FighterButtons.Down, FighterButtons.Heavy);
            Until(() => _fight.HitStop > 0, default, default);
            Assert.That((Player.Action, Opponent.Action), Is.EqualTo((FighterAction.Finisher, FighterAction.Caught)));
            Assert.That(Player.Health, Is.EqualTo(300));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LastChord_HoldsWhoeverItHits_AndBothAreFreeOnTheSameTick(bool byPlayer)
        {
            WalkTo(Close);
            FillBoth();
            var attacker = byPlayer ? Player : Opponent;
            var target = attacker.Opponent;
            var press = FighterButtons.Special;
            if (byPlayer) Tick(press, press, FighterButtons.None);
            else Tick(FighterButtons.None, FighterButtons.None, press, press);
            Until(() => attacker.Action == FighterAction.Finisher, default, default);

            var place = target.Position;
            Until(() => Happened(CombatEventKind.FinisherBurst), FighterButtons.Back, FighterButtons.Back);
            Assert.That(target.Position, Is.EqualTo(place), "Walking away must not work.");
            Assert.That(target.Health, Is.EqualTo(240));
            Assert.That(target.Action, Is.EqualTo(FighterAction.Down));

            Assert.That(_fight.HitStop, Is.EqualTo(Fight.FinisherHitStop));
            Tick(FighterButtons.Back, FighterButtons.Back, Fight.FinisherHitStop + attacker.Data.Finisher.Ending);
            Assert.That((attacker.Action, target.Action), Is.EqualTo((FighterAction.Finisher, FighterAction.Down)));
            Tick(FighterButtons.Back, FighterButtons.Back, 2);
            Assert.That((attacker.Action, target.Action), Is.EqualTo((FighterAction.WalkBack, FighterAction.WalkBack)));
        }

        [Test]
        public void LastChord_IsStoppedByAGuard()
        {
            WalkTo(Close);
            _fight.FillPower();
            Tick(FighterButtons.Special, FighterButtons.Special, FighterButtons.Back);
            Until(() => _fight.HitStop > 0, default, FighterButtons.Back);
            Assert.That(Opponent.Action, Is.EqualTo(FighterAction.BlockStun));
            Assert.That(Opponent.Health, Is.EqualTo(292));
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
            StartAndLand(FighterButtons.Forward | FighterButtons.Palm);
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

        /// <summary>A slide covers a quarter of what is left each tick, and ends with the stun.</summary>
        private static int SlideAfter(int push, int ticks)
        {
            var left = push;
            for (var i = 0; i < ticks; i++) left -= (left + 3) / 4;
            return push - left;
        }

        private static (GroundPosition, int, int, FighterAction, int) Shape(FighterState side) =>
            (side.Position, side.Health, side.Power, side.Action, side.Frame);

        private static FighterInput Random(System.Random random)
        {
            // Mostly walking in with now and then a press, or they would never meet.
            var held = random.Next(3) == 0 ? (FighterButtons)random.Next(512) : FighterButtons.Forward;
            return new FighterInput(held, random.Next(12) == 0 ? (FighterButtons)random.Next(512) : FighterButtons.None);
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
