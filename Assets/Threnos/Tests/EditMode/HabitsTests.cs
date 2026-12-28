using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;

namespace Threnos.Tests
{
    /// <summary>The computer opponent plays each fighter in that one's own way, and knows what every special is for.</summary>
    public sealed class HabitsTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const int LongestMatch = 40000;

        private static readonly string[] Files =
            { "marrow-quill", "vesper-lune", "tamsin-rook", "bako-thorne", "isolde-kray", "oriel-dace" };

        [Test]
        public void EveryFighter_UsesEveryMoveTheyHave([ValueSource(nameof(Files))] string file)
        {
            var own = SixFighters.Load(file);
            var moves = new HashSet<string>();
            for (var seed = 1; seed <= 12; seed++)
            {
                var other = SixFighters.Load(Files[seed % Files.Length]);
                Play(own, other, seed, match =>
                {
                    foreach (var combatEvent in match.Fight.Events)
                        if (combatEvent.Kind == CombatEventKind.MoveStarted && combatEvent.By == match.Fight.Opponent) moves.Add(combatEvent.Move.Id);
                });
            }

            Assert.That(moves, Is.EquivalentTo(own.Moves.Select(move => move.Id)));
        }

        [Test]
        public void EveryFighter_BeatsAPlayerWhoOnlyStands([ValueSource(nameof(Files))] string file)
        {
            var own = SixFighters.Load(file);
            var marrow = SixFighters.Load("marrow-quill");
            for (var seed = 1; seed <= 15; seed++)
            {
                var match = new Match(marrow, own, new OpponentMind(SixFighters.LoadMind(file), seed));
                for (var tick = 0; match.Phase != MatchPhase.MatchOver && tick < LongestMatch; tick++) match.Tick(default);
                Assert.That(match.Outcome, Is.EqualTo(MatchOutcome.OpponentWins), $"Seed {seed}");
            }
        }

        [Test]
        public void EveryFighter_BeatsAPlayerWhoOnlyMashes_MoreOftenThanNot([ValueSource(nameof(Files))] string file)
        {
            const int Matches = 20;
            var own = SixFighters.Load(file);
            var marrow = SixFighters.Load("marrow-quill");
            var wins = 0;
            for (var seed = 1; seed <= Matches; seed++)
            {
                var match = new Match(marrow, own, new OpponentMind(SixFighters.LoadMind(file), seed));
                for (var tick = 0; match.Phase != MatchPhase.MatchOver && tick < LongestMatch; tick++)
                {
                    var press = match.Fight.Distance > 1000 ? FighterButtons.Forward : tick % 9 == 0 ? FighterButtons.Light : None;
                    match.Tick(Press(press));
                }

                if (match.Outcome == MatchOutcome.OpponentWins) wins++;
            }

            Assert.That(wins, Is.GreaterThan(Matches / 2));
        }

        /// <summary>With full power, the button without its direction would be the finisher.</summary>
        [TestCase("tamsin-rook", "flare")]
        [TestCase("tamsin-rook", "long-haul")]
        [TestCase("bako-thorne", "boulder")]
        [TestCase("isolde-kray", "dead-drop")]
        [TestCase("marrow-quill", "needle-step", "jab")]
        public void ASpecial_IsPressedWithItsDirection(string file, string special, string first = null)
        {
            var match = Start("marrow-quill", file, Only(new AttackString(special, 9000, 1)));
            Assert.That(NextMove(match), Is.EqualTo(first ?? special));
        }

        [Test]
        public void AMoveForAfar_IsNotTriedFromNear()
        {
            var match = Start("marrow-quill", "bako-thorne", Only(new AttackString("two-stones", 9000, 1, nearest: 1600)), reaction: 1, rests: true);
            WalkTo(match, 1200);
            match.OpponentRests = false;
            for (var i = 0; i < 200; i++)
            {
                match.Tick(default);
                Assert.That(match.Fight.Opponent.Action, Is.Not.EqualTo(FighterAction.Attack));
            }
        }

        [TestCase(true, "slam")]
        [TestCase(false, "jab")]
        public void SomebodyWhoHoldsBack_IsGrabbedRatherThanStruck(bool holdsBack, string expected)
        {
            var match = Start("marrow-quill", "bako-thorne", Only(
                new AttackString(new[] { FighterButtons.Light }, 9000, 1000),
                new AttackString("slam", 9000, 1, weightOnGuard: 1000000)), reaction: 1);
            Assert.That(NextMove(match, holdsBack ? FighterButtons.Back : None), Is.EqualTo(expected));
        }

        /// <summary>The reel after Still Water is short, and seen late it would be over. But Vesper feels it in his hands.</summary>
        [Test]
        public void Vesper_CatchesAKickHeSeesComing_AndGivesItBackWhileTheyReel()
        {
            var habits = new HabitsData(
                "vesper-lune", 0, Rests, new[] { new AttackString("answer", 2700, 1) },
                whenAttacked: new[] { new MoveHabit("still-water", 2600, MoveHabit.Always) });
            var match = Start("marrow-quill", "vesper-lune", habits, reaction: 8);
            WalkTo(match, 1100);
            match.Tick(Press(FighterButtons.Heavy));
            var story = new List<string>();
            for (var i = 0; i < 90; i++)
            {
                foreach (var combatEvent in match.Fight.Events)
                {
                    if (combatEvent.By == match.Fight.Opponent && combatEvent.Kind is CombatEventKind.HitCaught or CombatEventKind.HitLanded)
                        story.Add($"{combatEvent.Kind} {combatEvent.Move.Id}");
                }

                match.Tick(default);
            }

            Assert.That(story, Is.EqualTo(new[] { "HitCaught still-water", "HitLanded answer" }));
        }

        [Test]
        public void Vesper_GivesNothingBack_WhileHeHoldsNothing()
        {
            var match = Start("marrow-quill", "vesper-lune", Only(new AttackString("answer", 2700, 1)));
            for (var i = 0; i < 300; i++)
            {
                match.Tick(default);
                Assert.That(match.Fight.Opponent.Action, Is.Not.EqualTo(FighterAction.Attack));
            }
        }

        [Test]
        public void Oriel_ComesCloser_WhileHerBombBurnsOnThem()
        {
            var habits = new HabitsData(
                "oriel-dace", 0, new[] { new RangeHabits(9000, 0, 1, 0, 0, 1000) }, new[] { new AttackString("paper-bomb", 9000, 1) });
            var match = Start("marrow-quill", "oriel-dace", habits);
            var burning = 0;
            var closer = 0;
            for (var i = 0; i < 400; i++)
            {
                match.Tick(default);
                if (match.Fight.Opponent.Bomb.State != BombState.Stuck || match.Fight.Opponent.Action == FighterAction.Attack) continue;
                burning++;
                if (match.Fight.Opponent.Action == FighterAction.WalkForward) closer++;
            }

            Assert.That(burning, Is.GreaterThan(20));
            Assert.That(closer, Is.GreaterThan(burning * 9 / 10));
        }

        [Test]
        public void ASpecialAfterAHit_IsTheFirstThatFits()
        {
            var habits = new HabitsData(
                "tamsin-rook", 0, new[] { new RangeHabits(9000, 1, 0, 0, 0, 1000) },
                new[] { new AttackString(new[] { FighterButtons.Light, FighterButtons.Light }, 1200, 1) },
                new[] { new MoveHabit("long-haul", 500, MoveHabit.Always), new MoveHabit("flare", 1700, MoveHabit.Always) });
            var match = Start("marrow-quill", "tamsin-rook", habits, specialChance: 100, reaction: 1, rests: true);
            WalkTo(match, 1000);
            match.OpponentRests = false;
            var moves = new[] { NextMove(match), NextMove(match) };
            Assert.That(moves, Is.EqualTo(new[] { "quick-jab", "flare" }), "Long Haul is not for this distance.");
        }

        private static IReadOnlyList<RangeHabits> Rests => new[] { new RangeHabits(9000, 0, 0, 0, 1, 0) };

        /// <summary>Attacks whenever it can, with nothing else.</summary>
        private static HabitsData Only(params AttackString[] attacks) =>
            new HabitsData("nobody", 0, new[] { new RangeHabits(9000, 0, 0, 0, 1, 1000) }, attacks);

        private static Match Start(
            string player, string opponent, HabitsData habits, int reaction = 10, int specialChance = 0, bool rests = false)
        {
            var mind = new MindData("Test", reaction, 0, 5, 0, 0, 0, 100, 100, specialChance, 0, 0, 1, 0, 9, 0, habits);
            var match = new Match(SixFighters.Load(player), SixFighters.Load(opponent), new OpponentMind(mind, 1)) { OpponentRests = rests };
            while (match.Phase != MatchPhase.Fighting) match.Tick(default);
            return match;
        }

        private static string NextMove(Match match, FighterButtons held = None)
        {
            for (var i = 0; i < 200; i++)
            {
                match.Tick(Hold(held));
                foreach (var combatEvent in match.Fight.Events)
                    if (combatEvent.Kind == CombatEventKind.MoveStarted && combatEvent.By == match.Fight.Opponent) return combatEvent.Move.Id;
            }

            return null;
        }

        private static void WalkTo(Match match, int distance)
        {
            while (match.Fight.Distance > distance) match.Tick(Hold(FighterButtons.Forward));
        }

        private static FighterInput Hold(FighterButtons direction) => new FighterInput(direction, None);

        private static FighterInput Press(FighterButtons press) => new FighterInput(press, press & FighterButtons.Attacks);

        /// <summary>A whole match, both sides played by the computer.</summary>
        private static void Play(FighterData own, FighterData other, int seed, System.Action<Match> look)
        {
            var match = new Match(other, own, new OpponentMind(SixFighters.LoadMind(own.Id), seed));
            var player = new EchoHands(SixFighters.LoadMind(other.Id), 700 + seed, playsFighter: true);
            for (var tick = 0; match.Phase != MatchPhase.MatchOver; tick++)
            {
                Assert.That(tick, Is.LessThan(LongestMatch), "The match never ended.");
                match.Tick(player.Press(match));
                look(match);
            }
        }
    }
}
