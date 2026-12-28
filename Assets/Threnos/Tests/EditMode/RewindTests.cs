using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Threnos.Combat;

namespace Threnos.Tests
{
    /// <summary>Going back a few ticks and playing them again has to lead to exactly the same match, as if it had never happened.</summary>
    public sealed class RewindTests
    {
        private const int RewindTicks = 8;

        /// <summary>Set it to 1000 for the full check of <c>docs/ONLINE.md</c>, as in <c>THRENOS_MATCHES=1000 tools/test.sh</c>.</summary>
        private const string MatchesVariable = "THRENOS_MATCHES";
        private const int UsualMatches = 108;

        /// <summary>Enough for three rounds to the last second with every freeze and finisher.</summary>
        private const int LongestMatch = 40000;

        private FighterData[] _fighters;
        private Dictionary<string, MindData> _minds;

        private enum Hands
        {
            EchoAgainstEcho,
            RandomAgainstEcho,
            TwoPeople,
        }

        [OneTimeSetUp]
        public void Load()
        {
            _fighters = SixFighters.Load();
            _minds = SixFighters.LoadMinds();
        }

        /// <summary>At every tick of every match. A second match with the same presses is never taken back.</summary>
        [Test]
        public void GoingBackEightTicks_AtEveryTick_ChangesNothing()
        {
            var matches = int.TryParse(Environment.GetEnvironmentVariable(MatchesVariable), out var wanted) ? wanted : UsualMatches;
            var seen = new Seen();
            var faults = new ConcurrentBag<string>();
            var ticks = new ConcurrentBag<int>();
            Parallel.For(0, matches, number =>
            {
                var fault = PlayTakingBack(number, seen, out var played);
                ticks.Add(played);
                if (fault != null) faults.Add($"Match {number}: {fault}");
            });

            TestContext.WriteLine($"{matches} matches, {ticks.Sum(tick => (long)tick)} ticks, {seen.Moves.Count} different moves");
            Assert.That(faults, Is.Empty);
            Assert.That(seen.Kinds.Keys, Is.EquivalentTo(Enum.GetValues(typeof(CombatEventKind))), "Something never happened.");
            Assert.That(seen.Actions.Keys, Is.EquivalentTo(Enum.GetValues(typeof(FighterAction))), "Something was never done.");
            Assert.That(seen.Moves.Keys, Is.EquivalentTo(_fighters.SelectMany(fighter => fighter.Moves)), "A move never started.");
        }

        /// <summary>As online: the ticks taken back were played with a wrong guess, so everything in them went differently.</summary>
        [Test]
        public void TakingBackAWrongGuess_LeavesNoTraceOfIt()
        {
            var faults = new ConcurrentBag<string>();
            Parallel.For(0, Pairs, number =>
            {
                var (match, straight) = (TwoPeople(number), TwoPeople(number));
                var (first, second) = PressesOf(number);
                var (wrongFirst, wrongSecond) = PressesOf(number + Pairs);
                var (before, now, expected) = (new SavedMoment(), new SavedMoment(), new SavedMoment());
                for (var tick = 0; match.Phase != MatchPhase.MatchOver && tick < LongestMatch; tick++)
                {
                    match.Save(before);
                    for (var i = 0; i < RewindTicks; i++) match.Tick(wrongFirst.Next(), wrongSecond.Next());
                    match.Restore(before);

                    var (one, two) = (first.Next(), second.Next());
                    match.Tick(one, two);
                    straight.Tick(one, two);
                    if (AreEqual(match, straight, now, expected)) continue;

                    faults.Add($"Match {number}, tick {tick}: {Difference(match, straight)}");
                    return;
                }
            });

            Assert.That(faults, Is.Empty);
        }

        /// <summary>A moment holds everything: a match that was not there before can go on from it.</summary>
        [Test]
        public void ANewMatch_GoesOnFromASavedMoment()
        {
            for (var number = 0; number < Pairs; number++)
            {
                var (match, other) = (TwoPeople(number), TwoPeople(number));
                var (first, second) = PressesOf(number);
                var now = new SavedMoment();
                for (var tick = 0; tick < 1500; tick++) match.Tick(first.Next(), second.Next());
                match.Save(now);
                other.Restore(now);
                for (var tick = 0; tick < 1500; tick++)
                {
                    var (one, two) = (first.Next(), second.Next());
                    match.Tick(one, two);
                    other.Tick(one, two);
                }

                Assert.That(Difference(match, other), Is.Null, $"Match {number}");
            }
        }

        private int Pairs => _fighters.Length * _fighters.Length;

        /// <returns>What went wrong, or null.</returns>
        private string PlayTakingBack(int number, Seen seen, out int tick)
        {
            // Every pair meets with each kind of hands before one comes again.
            var hands = (Hands)(number / Pairs % 3);
            var (match, straight) = (NewMatch(number, hands), NewMatch(number, hands));
            var (first, second) = PressesOf(number);
            var echo = hands == Hands.EchoAgainstEcho ? new OpponentMind(_minds[PairOf(number).Item1.Id], number + 5000) : null;
            var saved = new SavedMoment[RewindTicks + 1];
            for (var i = 0; i < saved.Length; i++) saved[i] = new SavedMoment();
            var pressed = new (FighterInput First, FighterInput Second)[RewindTicks + 1];
            var (now, expected) = (new SavedMoment(), new SavedMoment());
            var events = new List<CombatEvent>();
            var round = 0;
            for (tick = 0; match.Phase != MatchPhase.MatchOver; tick++)
            {
                if (tick == LongestMatch) return "It never ended.";

                if (echo != null && match.Round != round) echo.Forget(match.Fight.Fighter);
                round = match.Round;
                var one = echo == null ? first.Next() : match.Phase == MatchPhase.Fighting ? echo.Decide(match.Fight.Fighter) : default;
                var two = second.Next();
                match.Save(saved[tick % saved.Length]);
                pressed[tick % saved.Length] = (one, two);
                Tick(match, one, two);
                Tick(straight, one, two);
                seen.Look(match.Fight);
                if (tick >= RewindTicks)
                {
                    events.Clear();
                    for (var i = 0; i < match.Fight.Events.Count; i++) events.Add(match.Fight.Events[i]);
                    match.Restore(saved[(tick - RewindTicks) % saved.Length]);
                    for (var again = tick - RewindTicks; again <= tick; again++)
                    {
                        var (oldOne, oldTwo) = pressed[again % saved.Length];
                        Tick(match, oldOne, oldTwo);
                    }

                    if (!AreEqual(match.Fight.Events, events)) return $"Tick {tick} reported something else the second time.";
                }

                if (!AreEqual(match, straight, now, expected)) return $"Tick {tick}: {Difference(match, straight)}";
            }

            return match.Outcome == straight.Outcome ? null : "Another one won.";
        }

        private static void Tick(Match match, in FighterInput one, in FighterInput two)
        {
            if (match.Mind == null) match.Tick(one, two);
            else match.Tick(one);
        }

        private static bool AreEqual(Match a, Match b, SavedMoment intoA, SavedMoment intoB)
        {
            a.Save(intoA);
            b.Save(intoB);
            return intoA.ComputeChecksum() == intoB.ComputeChecksum();
        }

        /// <summary>Field by field, because comparing whole structs allocates memory, and this happens millions of times.</summary>
        private static bool AreEqual(IReadOnlyList<CombatEvent> a, IReadOnlyList<CombatEvent> b)
        {
            if (a.Count != b.Count) return false;

            for (var i = 0; i < a.Count; i++)
            {
                var (one, two) = (a[i], b[i]);
                if (one.Kind != two.Kind || one.By != two.By || one.Move != two.Move || one.Frame != two.Frame ||
                    one.Damage != two.Damage || one.Index != two.Index || one.IsByBomb != two.IsByBomb) return false;
            }

            return true;
        }

        private static string Difference(Match a, Match b)
        {
            var (one, two) = (new SavedMoment(withNames: true), new SavedMoment());
            a.Save(one);
            b.Save(two);
            return one.FirstDifference(two);
        }

        private Match NewMatch(int number, Hands hands)
        {
            if (hands == Hands.TwoPeople) return TwoPeople(number);

            var (fighter, opponent) = PairOf(number);
            return new Match(fighter, opponent, new OpponentMind(_minds[opponent.Id], number + 1));
        }

        private Match TwoPeople(int number)
        {
            var (fighter, opponent) = PairOf(number);
            return new Match(fighter, opponent);
        }

        private (RandomPresses, RandomPresses) PressesOf(int number)
        {
            var (fighter, opponent) = PairOf(number);
            return (new RandomPresses(fighter, number * 2 + 1), new RandomPresses(opponent, number * 2 + 2));
        }

        private (FighterData, FighterData) PairOf(int number) =>
            (_fighters[number % _fighters.Length], _fighters[number / _fighters.Length % _fighters.Length]);

        /// <summary>What happened in all matches together. A state that never came up was not tested.</summary>
        private sealed class Seen
        {
            public ConcurrentDictionary<CombatEventKind, bool> Kinds { get; } = new ConcurrentDictionary<CombatEventKind, bool>();
            public ConcurrentDictionary<FighterAction, bool> Actions { get; } = new ConcurrentDictionary<FighterAction, bool>();
            public ConcurrentDictionary<MoveData, bool> Moves { get; } = new ConcurrentDictionary<MoveData, bool>();

            public void Look(Fight fight)
            {
                Look(fight.Fighter);
                Look(fight.Opponent);
                for (var i = 0; i < fight.Events.Count; i++) Kinds.TryAdd(fight.Events[i].Kind, true);
            }

            private void Look(FighterState side)
            {
                Actions.TryAdd(side.Action, true);
                if (side.Move != null) Moves.TryAdd(side.Move, true);
            }
        }
    }
}
