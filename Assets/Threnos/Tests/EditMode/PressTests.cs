using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>No reasonable press is lost: not in a move, not in its freeze, not while stunned, however fast the tapping.</summary>
    public sealed class PressTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const FighterButtons Light = FighterButtons.Light;
        private const FighterButtons Heavy = FighterButtons.Heavy;
        private const FighterButtons Palm = FighterButtons.Palm;
        private const int Close = 900;

        private FighterData _marrow;

        [SetUp]
        public void SetUp()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Threnos/Data/marrow-quill.json");
            _marrow = FighterFile.Parse(file.text);
        }

        [Test]
        public void OnePress_InTheFreezeOfAHit_StartsAStrike(
            [Values("jab", "low-kick", "knee", "spinning-back-kick", "palm")] string id,
            [Values(Light, Heavy, Palm)] FighterButtons press)
        {
            var move = _marrow.FindMove(id);
            for (var wait = 0; wait < move.Hit.HitStop; wait++)
            {
                var fight = InReachOfTheDummy();
                Start(fight, move);
                while (fight.HitStop == 0) fight.Tick(default);
                Tick(fight, None, wait);
                var strikes = StrikesAfter(fight, press, 1, 1, move.Frames.Total);
                Assert.That(strikes, Has.Count.EqualTo(1), $"Pressed {wait} ticks into the freeze.");
            }
        }

        [Test]
        public void OneLightPress_AnywhereInAMoveThatHits_StartsAStrike(
            [Values("jab", "low-kick", "knee", "spinning-back-kick", "palm")] string id)
        {
            var move = _marrow.FindMove(id);
            for (var frame = 2; frame < move.Frames.Total + move.Hit.HitStop; frame++)
            {
                var fight = InReachOfTheDummy();
                Start(fight, move);
                Tick(fight, None, frame - 2);
                var strikes = StrikesAfter(fight, Light, 1, 1, move.Frames.Total + move.Hit.HitStop);
                Assert.That(strikes, Has.Count.EqualTo(1), $"Pressed on tick {frame}.");
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        [TestCase(8)]
        [TestCase(12)]
        public void ComboTypedAtAnySpeed_KeepsEveryStep(int gap)
        {
            var fight = InReachOfTheDummy();
            var strikes = new List<string>();
            foreach (var press in new[] { Light, Light, Heavy }) strikes.AddRange(StrikesAfter(fight, press, 1, 1, gap));
            strikes.AddRange(StrikesAfter(fight, None, 1, 1, 80));
            Assert.That(strikes, Is.EqualTo(new[] { "jab", "cross", "spinning-back-kick" }));
        }

        [Test]
        public void TappingFast_KeepsTheFighterAttacking([Values(5, 8, 12)] int tapsPerSecond, [Values(Light, Heavy, Palm)] FighterButtons button)
        {
            var fight = InReachOfTheDummy();
            var gap = CombatClock.TicksPerSecond / tapsPerSecond;
            Tick(fight, button, 1, button);
            for (var tick = 1; tick < 1200; tick++)
            {
                Tick(fight, button, 1, tick % gap == 0 ? button : None);
                Assert.That(fight.Fighter.Action, Is.EqualTo(FighterAction.Attack), $"Tick {tick}");
            }
        }

        [Test]
        public void AfterTheTapping_AtMostTwoMoreStrikesCome()
        {
            var fight = InReachOfTheDummy();
            StrikesAfter(fight, Light, 20, 3, 0);
            Assert.That(StrikesAfter(fight, None, 1, 1, 200).Count, Is.LessThanOrEqualTo(InputBuffer.MostPresses));
        }

        [TestCase(None)]
        [TestCase(FighterButtons.Back)]
        public void OnePress_AtAnyMomentOfAStun_CountsOnTheFirstFreeTick(FighterButtons guard)
        {
            var kick = _marrow.FindMove("spinning-back-kick");
            var stun = guard == None ? kick.Hit.HitStun : kick.Hit.BlockStun;
            for (var wait = 0; wait < kick.Hit.HitStop + stun; wait++)
            {
                var fight = Duel();
                fight.Tick(new FighterInput(Heavy, Heavy), new FighterInput(guard, None));
                while (fight.HitStop == 0) fight.Tick(default, new FighterInput(guard, None));
                for (var i = 0; i < wait; i++) fight.Tick(default, default);
                fight.Tick(default, new FighterInput(Light, Light));
                for (var i = wait + 1; i < kick.Hit.HitStop + stun; i++) fight.Tick(default, default);
                Assert.That(fight.Opponent.Action, Is.EqualTo(guard == None ? FighterAction.HitStun : FighterAction.BlockStun));
                fight.Tick(default, default);
                Assert.That(fight.Opponent.Move?.Id, Is.EqualTo("jab"), $"Pressed {wait} ticks into the stun.");
            }
        }

        /// <summary>In a stun the plan changes, so what was pressed last is what counts.</summary>
        [Test]
        public void TheLastPressOfAStun_IsTheOneThatCounts()
        {
            var fight = Duel();
            fight.Tick(new FighterInput(Heavy, Heavy), default);
            while (fight.HitStop == 0) fight.Tick(default, default);
            fight.Tick(default, new FighterInput(Light, Light));
            fight.Tick(default, new FighterInput(Palm, Palm));
            while (fight.Opponent.Action == FighterAction.HitStun) fight.Tick(default, default);
            Assert.That(fight.Opponent.Move.Id, Is.EqualTo("uppercut"));
        }

        [Test]
        public void PressesFromBeforeAHit_AreForgotten()
        {
            var fight = Duel();
            var press = new FighterInput(Light, Light);
            fight.Tick(new FighterInput(Light, Light), new FighterInput(Heavy, Heavy));
            fight.Tick(default, press);
            fight.Tick(default, press);
            while (fight.Opponent.Action != FighterAction.HitStun) fight.Tick(default, default);
            while (fight.Opponent.Action == FighterAction.HitStun) fight.Tick(default, default);
            Assert.That(fight.Opponent.Action, Is.EqualTo(FighterAction.Idle));
        }

        [Test]
        public void ASidestep_GoesAheadOfWaitingStrikes()
        {
            var fight = InReachOfTheDummy();
            Tick(fight, Light, 1, Light);
            Tick(fight, Light, 1, Light);
            Tick(fight, Light, 1, Light);
            Tick(fight, None, 1, FighterButtons.SidestepLeft);
            while (fight.Fighter.Action == FighterAction.Attack) fight.Tick(default);
            Assert.That(fight.Fighter.Action, Is.EqualTo(FighterAction.Sidestep));
        }

        private Fight InReachOfTheDummy()
        {
            var fight = Fight.Practice(_marrow);
            while (fight.Distance > Close) Tick(fight, FighterButtons.Forward, 1);
            return fight;
        }

        private Fight Duel()
        {
            var fight = Fight.Duel(_marrow, _marrow);
            while (fight.Distance > Close) fight.Tick(new FighterInput(FighterButtons.Forward, None), default);
            fight.Tick(default, default);
            return fight;
        }

        private static void Start(Fight fight, MoveData move)
        {
            var held = move.Direction switch
            {
                MoveDirection.Down => FighterButtons.Down,
                MoveDirection.Forward => FighterButtons.Forward,
                _ => None,
            };
            Tick(fight, held | move.Button, 1, move.Button);
            Assert.That(fight.Fighter.Move, Is.SameAs(move));
        }

        /// <summary>Presses the button some times, waits, and returns the strikes that started.</summary>
        private static List<string> StrikesAfter(Fight fight, FighterButtons button, int times, int gap, int wait)
        {
            var strikes = new List<string>();
            for (var tick = 0; tick < times * gap + wait; tick++)
            {
                var isPress = tick < times * gap && tick % gap == 0;
                Tick(fight, None, 1, isPress ? button : None);
                strikes.AddRange(fight.Events.Where(e => e.Kind == CombatEventKind.MoveStarted).Select(e => e.Move.Id));
            }

            return strikes;
        }

        private static void Tick(Fight fight, FighterButtons held, int times, FighterButtons pressed = None)
        {
            for (var i = 0; i < times; i++) fight.Tick(new FighterInput(held, pressed));
        }
    }
}
