using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Threnos.Combat;

namespace Threnos.Editor
{
    /// <summary>Lets the computer play every fighter against every other one, many times, and says which pairs are not even.
    /// It measures a fighter together with that one's habits, not what a good player can do with them.</summary>
    internal sealed class BalanceTable
    {
        /// <summary>Longer than three rounds with every finisher in them. Then something never ends.</summary>
        private const int LongestMatch = 40000;

        /// <summary>Neighboring seeds begin with similar numbers, so they are spread out. Large and odd.</summary>
        private const int SeedStep = 1640531527;

        private readonly string[] _fighters;

        private BalanceTable(string[] fighters, BalancePair[] pairs)
        {
            _fighters = fighters;
            Pairs = pairs;
        }

        /// <summary>Every pair once.</summary>
        public IReadOnlyList<BalancePair> Pairs { get; }

        /// <param name="minds">How the computer plays each of the fighters, in the same order.</param>
        /// <param name="matches">For each pair. In half of them the second fighter is the one who moves first.</param>
        public static BalanceTable Play(IReadOnlyList<FighterData> fighters, IReadOnlyList<MindData> minds, int matches)
        {
            if (fighters.Count != minds.Count) throw new ArgumentException("Every fighter needs a mind.");
            if (matches < 1) throw new ArgumentOutOfRangeException(nameof(matches), matches, "Must be at least 1.");

            var pairs = new List<BalancePair>();
            for (var first = 0; first < fighters.Count; first++)
            {
                for (var second = first + 1; second < fighters.Count; second++)
                    pairs.Add(PlayPair(fighters[first], minds[first], fighters[second], minds[second], matches));
            }

            return new BalanceTable(fighters.Select(fighter => fighter.Id).ToArray(), pairs.ToArray());
        }

        public static BalancePair PlayPair(FighterData first, MindData firstMind, FighterData second, MindData secondMind, int matches)
        {
            var pair = new BalancePair(first.Id, second.Id);
            Parallel.For(0, matches, i =>
            {
                var isTurned = i % 2 == 1;
                var match = isTurned
                    ? PlayMatch(second, secondMind, first, firstMind, i, out var rounds, out var roundsByTime)
                    : PlayMatch(first, firstMind, second, secondMind, i, out rounds, out roundsByTime);
                lock (pair) pair.Count(isTurned ? Turned(match) : match, rounds, roundsByTime);
            });
            return pair;
        }

        /// <summary>How much of all matches goes to this fighter, in percent.</summary>
        public double MeanShare(string fighter) =>
            _fighters.Where(other => other != fighter).Average(other => ShareOf(fighter, other));

        public double ShareOf(string fighter, string other)
        {
            var pair = Find(fighter, other);
            return pair.First == fighter ? pair.Share : 100 - pair.Share;
        }

        /// <summary>The table and the marked pairs, the worst first, as Markdown.</summary>
        public string Write()
        {
            var text = new StringBuilder();
            text.AppendLine($"{Pairs[0].Matches} matches for each pair, computer against computer. How often the row wins against the column, in %.");
            text.AppendLine($"**Bold** is outside {BalancePair.Lowest} to {BalancePair.Highest}. With `?` it could still be on the other side of that line by chance.");
            text.AppendLine("This is a fighter together with the computer's habits (Data/Habits). Look there first, before changing a fighter's numbers.");
            text.AppendLine();
            text.AppendLine($"| | {string.Join(" | ", _fighters)} | all |");
            text.AppendLine($"|---|{string.Concat(_fighters.Select(_ => "---|"))}---|");
            foreach (var row in _fighters)
                text.AppendLine($"| {row} | {string.Join(" | ", _fighters.Select(column => Cell(row, column)))} | {Whole(MeanShare(row))} |");

            text.AppendLine();
            var marked = Pairs.Where(pair => pair.IsMarked).OrderByDescending(pair => Math.Abs(pair.Share - 50)).ToArray();
            text.AppendLine($"{marked.Length} of {Pairs.Count} pairs are marked, the worst first:");
            text.AppendLine();
            foreach (var pair in marked)
            {
                var isFirstBetter = pair.Share > 50;
                text.AppendLine(
                    $"- {(isFirstBetter ? pair.First : pair.Second)} beats {(isFirstBetter ? pair.Second : pair.First)} in " +
                    $"{Whole(Math.Max(pair.Share, 100 - pair.Share))}% (chance: {pair.Margin.ToString("0.0", CultureInfo.InvariantCulture)} up or down)" +
                    (pair.IsCertain ? "" : ", not certain"));
            }

            text.AppendLine();
            text.AppendLine($"Rounds that ended by time: {Whole(100.0 * Pairs.Sum(pair => pair.RoundsByTime) / Pairs.Sum(pair => pair.Rounds))}%.");
            return text.ToString();
        }

        /// <returns>Who won, seen from the first fighter.</returns>
        private static MatchOutcome PlayMatch(
            FighterData first, MindData firstMind, FighterData second, MindData secondMind, int number, out int rounds, out int roundsByTime)
        {
            var match = new Match(first, second);
            var one = new OpponentMind(firstMind, unchecked((2 * number + 1) * SeedStep));
            var two = new OpponentMind(secondMind, unchecked((2 * number + 2) * SeedStep));
            one.Meet(match.Fight.Fighter);
            two.Meet(match.Fight.Opponent);
            one.Forget(match.Fight.Fighter);
            two.Forget(match.Fight.Opponent);
            rounds = 0;
            roundsByTime = 0;
            for (var tick = 0; tick < LongestMatch; tick++)
            {
                var before = match.Phase;
                if (before == MatchPhase.Fighting && match.TicksLeft > 0)
                    match.Tick(one.Decide(match.Fight.Fighter), two.Decide(match.Fight.Opponent));
                else match.Tick(default, default);

                if (before == MatchPhase.Fighting && match.Phase == MatchPhase.RoundOver)
                {
                    rounds++;
                    if (match.EndedByTime) roundsByTime++;
                }

                if (match.Phase == MatchPhase.MatchOver) return match.Outcome;
                if (!match.RoundBegins) continue;
                one.Forget(match.Fight.Fighter);
                two.Forget(match.Fight.Opponent);
            }

            throw new InvalidOperationException($"{first.Id} against {second.Id}, match {number}, never ends.");
        }

        private static MatchOutcome Turned(MatchOutcome outcome) => outcome switch
        {
            MatchOutcome.FighterWins => MatchOutcome.OpponentWins,
            MatchOutcome.OpponentWins => MatchOutcome.FighterWins,
            _ => outcome,
        };

        private BalancePair Find(string fighter, string other) => Pairs.First(pair =>
            (pair.First == fighter && pair.Second == other) || (pair.First == other && pair.Second == fighter));

        private string Cell(string row, string column)
        {
            if (row == column) return "";

            var pair = Find(row, column);
            var share = Whole(ShareOf(row, column));
            return (pair.IsMarked ? $"**{share}**" : share) + (pair.IsCertain ? "" : " ?");
        }

        private static string Whole(double percent) => percent.ToString("0", CultureInfo.InvariantCulture);
    }
}
