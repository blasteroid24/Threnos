using System;
using Threnos.Combat;

namespace Threnos.Editor
{
    /// <summary>What came out of many matches between two fighters, both played by the computer.</summary>
    internal sealed class BalancePair
    {
        /// <summary>In percent of the matches. Outside of this a pair is marked.</summary>
        public const int Lowest = 45;
        public const int Highest = 55;

        /// <summary>So many standard deviations hold the true value 95 times out of 100.</summary>
        private const double Certainty = 1.96;

        public BalancePair(string first, string second)
        {
            First = first;
            Second = second;
        }

        public string First { get; }
        public string Second { get; }
        public int Matches { get; private set; }
        public int FirstWins { get; private set; }
        public int SecondWins { get; private set; }
        public int Draws => Matches - FirstWins - SecondWins;
        public int Rounds { get; private set; }
        public int RoundsByTime { get; private set; }

        /// <summary>How much of the matches goes to the first of the two, in percent. A draw is half a win for both.</summary>
        public double Share => 100.0 * (FirstWins + Draws / 2.0) / Matches;

        /// <summary>How far the share can be off by chance alone, up or down.</summary>
        public double Margin => 100.0 * Certainty * Math.Sqrt(Share / 100 * (1 - Share / 100) / Matches);

        public bool IsMarked => Share < Lowest || Share > Highest;

        /// <summary>Whether it would be marked, or not, even if chance had its full say.</summary>
        public bool IsCertain => IsMarked
            ? Share + Margin < Lowest || Share - Margin > Highest
            : Share - Margin >= Lowest && Share + Margin <= Highest;

        /// <param name="outcome">Seen from the first of the two.</param>
        public void Count(MatchOutcome outcome, int rounds, int roundsByTime)
        {
            Matches++;
            if (outcome == MatchOutcome.FighterWins) FirstWins++;
            if (outcome == MatchOutcome.OpponentWins) SecondWins++;
            Rounds += rounds;
            RoundsByTime += roundsByTime;
        }
    }
}
