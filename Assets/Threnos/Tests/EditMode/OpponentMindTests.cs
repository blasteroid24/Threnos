using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>The computer opponent: late like a person, not perfect, and the same for the same seed.</summary>
    public sealed class OpponentMindTests
    {
        private const int KickRange = 1000;
        private const int KickTip = 1450;

        private FighterData _marrow;
        private MindData _medium;

        [SetUp]
        public void SetUp()
        {
            _marrow = FighterFile.Parse(Load("marrow-quill"));
            _medium = MindFile.Parse(Load("opponent-medium"));
        }

        // The kick hits on frame 14. Seen 10 ticks late there is still time for the guard; seen 14 late there is none.
        [TestCase(10, CombatEventKind.HitBlocked)]
        [TestCase(14, CombatEventKind.HitLanded)]
        public void Guard_ComesUp_OnlyAfterTheReactionTime(int reaction, CombatEventKind expected)
        {
            var match = StartFight(new OpponentMind(Blocker(reaction, blockChance: 100), seed: 1));
            WalkTo(match, KickRange);
            Press(match, FighterButtons.Heavy);
            for (var i = 0; i < 40; i++)
            {
                foreach (var combatEvent in match.Fight.Events)
                {
                    if (combatEvent.Kind == CombatEventKind.MoveStarted) continue;
                    Assert.That(combatEvent.Kind, Is.EqualTo(expected));
                    return;
                }

                match.Tick(default);
            }

            Assert.Fail("The kick never arrived.");
        }

        [Test]
        public void Guard_IsForgottenSometimes()
        {
            var (blocked, hit) = (0, 0);
            for (var seed = 1; seed <= 60; seed++)
            {
                var match = StartFight(new OpponentMind(Blocker(reaction: 10, blockChance: 50), seed));
                WalkTo(match, KickRange);
                Press(match, FighterButtons.Heavy);
                for (var i = 0; i < 40 && match.Fight.Opponent.HitBy == null; i++) match.Tick(default);
                if (match.Fight.Opponent.Action == FighterAction.BlockStun) blocked++;
                else hit++;
            }

            Assert.That(blocked, Is.InRange(15, 45));
            Assert.That(hit, Is.InRange(15, 45));
        }

        [Test]
        public void SameSeed_PlaysTheSameMatch_AndAnotherSeedDoesNot()
        {
            var (first, same, other) = (Story(seed: 7), Story(seed: 7), Story(seed: 8));
            Assert.That(same, Is.EqualTo(first));
            Assert.That(other, Is.Not.EqualTo(first));
        }

        [Test]
        public void Medium_UsesEverythingItHas()
        {
            var moves = new HashSet<string>();
            var actions = new HashSet<FighterAction>();
            for (var seed = 1; seed <= 12; seed++)
            {
                var player = new OpponentMind(_medium, 100 + seed);
                var match = new Match(_marrow, _marrow, new OpponentMind(_medium, seed));
                Play(match, player, () =>
                {
                    actions.Add(match.Fight.Opponent.Action);
                    if (match.Fight.Opponent.Move != null) moves.Add(match.Fight.Opponent.Move.Id);
                });
            }

            Assert.That(moves, Is.EquivalentTo(_marrow.Moves.Select(move => move.Id)), string.Join(", ", moves));
            Assert.That(actions, Is.SupersetOf(new[]
            {
                FighterAction.WalkForward, FighterAction.WalkBack, FighterAction.Sidestep, FighterAction.Guard,
                FighterAction.BlockStun, FighterAction.HitStun, FighterAction.Finisher, FighterAction.Caught,
                FighterAction.DashForward, FighterAction.DashBack,
            }));
        }

        [Test]
        public void Medium_BeatsAPlayerWhoOnlyStands_ButNotOneOfItsOwnKindEveryTime()
        {
            var wins = 0;
            for (var seed = 1; seed <= 40; seed++)
            {
                var idle = new Match(_marrow, _marrow, new OpponentMind(_medium, seed));
                Play(idle, null, null);
                Assert.That(idle.Outcome, Is.EqualTo(MatchOutcome.OpponentWins), $"Seed {seed}");

                var even = new Match(_marrow, _marrow, new OpponentMind(_medium, seed));
                Play(even, new OpponentMind(_medium, 500 + seed), null);
                if (even.Outcome == MatchOutcome.OpponentWins) wins++;
            }

            Assert.That(wins, Is.InRange(10, 30));
        }

        /// <summary>It gets no shortcut: the row costs it the same strikes and time as a player.</summary>
        [Test]
        public void SpecialWithACommand_ComesOnlyAfterTheStrikesOfItsRow()
        {
            var specials = 0;
            for (var seed = 1; seed <= 12; seed++)
            {
                var match = new Match(_marrow, _marrow, new OpponentMind(_medium, seed));
                string before = null;
                Play(match, null, () =>
                {
                    var move = match.Fight.Opponent.Move;
                    if (move != null && move.Id != before && move.Command.Count > 0)
                    {
                        specials++;
                        Assert.That(before, Is.Not.Null, $"{move.Id} came from nothing.");
                    }

                    before = move?.Id;
                });
            }

            Assert.That(specials, Is.GreaterThan(10));
        }

        /// <summary>The kick pushes it back while its late picture still shows the old distance. A jab from there meets only air.</summary>
        [Test]
        public void AfterGuardingAKick_ItAnswersWithAMoveThatReaches()
        {
            var answers = 0;
            for (var seed = 1; seed <= 20; seed++)
            {
                var match = StartFight(new OpponentMind(Punisher(), seed));
                WalkTo(match, KickTip);
                Press(match, FighterButtons.Heavy);
                for (var i = 0; i < 80; i++)
                {
                    match.Tick(default);
                    foreach (var combatEvent in match.Fight.Events)
                    {
                        if (combatEvent.Kind != CombatEventKind.MoveStarted || combatEvent.By != match.Fight.Opponent) continue;
                        answers++;
                        Assert.That(combatEvent.Move.Id, Is.EqualTo("palm"), $"Seed {seed}");
                    }
                }
            }

            Assert.That(answers, Is.GreaterThanOrEqualTo(20));
        }

        /// <summary>Its reaction is 10 to 30 ticks here, and the kick hits on frame 14, so it is often too late.</summary>
        [Test]
        public void AStrikeThatCaughtItTwice_IsSeenAsEarlyAsItEverCan()
        {
            var expected = 0;
            for (var seed = 1; seed <= 20; seed++)
            {
                var hits = Kicks(seed, recognizeChance: 100);
                var caught = 0;
                foreach (var hit in hits)
                {
                    if (caught >= 2) Assert.That(hit, Is.False, $"Seed {seed}: it knew this kick.");
                    if (hit) caught++;
                }

                if (caught == 2) expected++;
            }

            Assert.That(expected, Is.GreaterThan(10), "It was hardly ever caught twice, so this showed little.");
            Assert.That(Enumerable.Range(1, 20).Count(seed => Kicks(seed, recognizeChance: 0).Count(hit => hit) > 2), Is.GreaterThan(10));
        }

        /// <summary>No strike is known at the start of a round, and none is seen faster than a person could.</summary>
        [Test]
        public void KnowingAStrike_NeverBeatsItsOwnBestReaction()
        {
            var match = StartFight(new OpponentMind(Blocker(14, blockChance: 100, recognizeChance: 100), seed: 1));
            for (var i = 0; i < 6; i++) Assert.That(KickOnce(match), Is.True, $"Kick {i}");
        }

        [Test]
        public void MashingOneButton_DoesNotBeatMedium()
        {
            var wins = 0;
            for (var seed = 1; seed <= 40; seed++)
            {
                var match = new Match(_marrow, _marrow, new OpponentMind(_medium, seed));
                for (var tick = 0; match.Phase != MatchPhase.MatchOver; tick++)
                {
                    Assert.That(tick, Is.LessThan(40000), "The match never ended.");
                    var press = match.Fight.Distance > KickRange ? FighterButtons.Forward
                        : tick % 9 == 0 ? FighterButtons.Light : FighterButtons.None;
                    match.Tick(new FighterInput(press, press & FighterButtons.Attacks));
                }

                if (match.Outcome == MatchOutcome.OpponentWins) wins++;
            }

            Assert.That(wins, Is.GreaterThan(20));
        }

        private static string Load(string name) =>
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{name}.json").text;

        /// <summary>Stands still and only ever blocks.</summary>
        private static MindData Blocker(int reaction, int blockChance, int spread = 0, int recognizeChance = 0) => new MindData(
            "Blocker", reaction, spread, 30, 0, blockChance, 0, 0, 0, 0, 0, 0, 0, 0, 2, recognizeChance,
            new[] { new RangeHabits(9000, 0, 0, 0, 1, 0) },
            new[] { new AttackString(new[] { FighterButtons.Light }, 1, 1) });

        /// <summary>Blocks and hits back every time, with a jab from close and a palm from a little farther.</summary>
        private static MindData Punisher() => new MindData(
            "Punisher", 10, 0, 30, 0, 100, 0, 100, 0, 0, 0, 0, 0, 0, 1, 0,
            new[] { new RangeHabits(9000, 0, 0, 0, 1, 0) },
            new[]
            {
                new AttackString(new[] { FighterButtons.Light }, 1200, 1000),
                new AttackString(new[] { FighterButtons.Forward | FighterButtons.Palm }, 1450, 1),
            });

        /// <summary>Eight kicks in one round, each on its own. True for each that hits.</summary>
        private List<bool> Kicks(int seed, int recognizeChance)
        {
            var match = StartFight(new OpponentMind(Blocker(10, blockChance: 100, spread: 20, recognizeChance), seed));
            return Enumerable.Range(0, 8).Select(_ => KickOnce(match)).ToList();
        }

        private static bool KickOnce(Match match)
        {
            WalkTo(match, KickRange);
            Press(match, FighterButtons.Heavy);
            bool? hit = null;
            for (var i = 0; i < 120; i++)
            {
                foreach (var combatEvent in match.Fight.Events)
                {
                    if (combatEvent.Kind == CombatEventKind.HitLanded) hit = true;
                    if (combatEvent.Kind == CombatEventKind.HitBlocked) hit = false;
                }

                match.Tick(default);
            }

            Assert.That(hit, Is.Not.Null, "The kick never arrived.");
            return hit.Value;
        }

        private Match StartFight(OpponentMind mind)
        {
            var match = new Match(_marrow, _marrow, mind);
            while (match.Phase != MatchPhase.Fighting) match.Tick(default);
            return match;
        }

        private static void WalkTo(Match match, int distance)
        {
            while (match.Fight.Distance > distance)
                match.Tick(new FighterInput(FighterButtons.Forward, FighterButtons.None));
        }

        private static void Press(Match match, FighterButtons button) => match.Tick(new FighterInput(button, button));

        /// <summary>Plays a whole match with a mind on the player's side too, or nobody.</summary>
        private static void Play(Match match, OpponentMind player, System.Action look)
        {
            var round = 0;
            for (var tick = 0; match.Phase != MatchPhase.MatchOver; tick++)
            {
                Assert.That(tick, Is.LessThan(40000), "The match never ended.");
                if (player != null && match.Round != round) player.Forget(match.Fight.Fighter);
                round = match.Round;
                var plays = player != null && match.Phase == MatchPhase.Fighting;
                match.Tick(plays ? player.Decide(match.Fight.Fighter) : default);
                look?.Invoke();
            }
        }

        private List<(int, int, GroundPosition)> Story(int seed)
        {
            var story = new List<(int, int, GroundPosition)>();
            var match = new Match(_marrow, _marrow, new OpponentMind(_medium, seed));
            var random = new System.Random(2);
            for (var tick = 0; tick < 6000; tick++)
            {
                match.Tick(new FighterInput((FighterButtons)random.Next(512), (FighterButtons)random.Next(512)));
                var opponent = match.Fight.Opponent;
                story.Add((match.Fight.Fighter.Health, opponent.Health, opponent.Position));
            }

            return story;
        }
    }
}
