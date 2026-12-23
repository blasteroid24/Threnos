using System;

namespace Threnos.Combat
{
    /// <summary>
    /// Rounds between two fighters. The first side to win two rounds wins. A round ends when one side has no health left, or
    /// when the time runs out: then the side with the larger share of its health wins. Equal shares give both the round.
    /// Every round starts with full health and full power.
    /// </summary>
    public sealed class Match
    {
        public const int RoundTicks = 60 * CombatClock.TicksPerSecond;
        public const int RoundsToWin = 2;
        public const int IntroTicks = 90;
        public const int RoundOverTicks = 150;

        /// <param name="mind">Plays the opponent.</param>
        public Match(FighterData fighter, FighterData opponent, OpponentMind mind)
        {
            Mind = mind ?? throw new ArgumentNullException(nameof(mind));
            Fight = Fight.Duel(fighter, opponent);
            Restart();
        }

        public Fight Fight { get; }
        public OpponentMind Mind { get; }

        /// <summary>For tests: the opponent only stands there.</summary>
        public bool OpponentRests { get; set; }

        public MatchPhase Phase { get; private set; }

        /// <summary>Ticks spent in the current phase.</summary>
        public int PhaseTick { get; private set; }

        /// <summary>Counted from 1.</summary>
        public int Round { get; private set; }

        public int TicksLeft { get; private set; }
        public int FighterRounds { get; private set; }
        public int OpponentRounds { get; private set; }
        public MatchOutcome RoundOutcome { get; private set; }
        public MatchOutcome Outcome { get; private set; }
        public bool EndedByTime { get; private set; }

        /// <summary>True on the tick that puts both sides back for a new round.</summary>
        public bool RoundBegins { get; private set; }

        /// <summary>Whether winning this round wins the match, whoever does it.</summary>
        public bool IsFinalRound => FighterRounds == RoundsToWin - 1 && OpponentRounds == RoundsToWin - 1;

        /// <summary>Rounded up, so it shows 0 only when the time is really over.</summary>
        public int SecondsLeft => (TicksLeft + CombatClock.TicksPerSecond - 1) / CombatClock.TicksPerSecond;

        public void Restart()
        {
            Round = 0;
            FighterRounds = 0;
            OpponentRounds = 0;
            Outcome = MatchOutcome.Undecided;
            StartRound();
        }

        public void Tick(in FighterInput input)
        {
            RoundBegins = false;
            PhaseTick++;
            switch (Phase)
            {
                case MatchPhase.Intro:
                    if (PhaseTick == IntroTicks) Enter(MatchPhase.Fighting);
                    break;
                case MatchPhase.Fighting:
                    RunRound(input);
                    break;
                case MatchPhase.RoundOver:
                    Fight.Tick(default);
                    if (PhaseTick < RoundOverTicks) break;
                    if (Outcome == MatchOutcome.Undecided) StartRound();
                    else Enter(MatchPhase.MatchOver);
                    break;
                case MatchPhase.MatchOver:
                    Fight.Tick(default);
                    break;
            }
        }

        private void RunRound(in FighterInput input)
        {
            if (TicksLeft == 0) Fight.Tick(default);
            else Fight.Tick(input, OpponentRests ? default : Mind.Decide(Fight.Opponent));

            // The finisher plays to its end, and stops the clock, so it is never cut off.
            if (Fight.IsInFinisher) return;

            if (Fight.Fighter.Health == 0 || Fight.Opponent.Health == 0)
            {
                EndRound(byTime: false);
                return;
            }

            if (TicksLeft > 0)
            {
                TicksLeft--;
                if (TicksLeft == 0) Fight.ForgetPresses();
            }

            // A move that started in time still counts.
            if (TicksLeft == 0 && !Fight.IsInMove) EndRound(byTime: true);
        }

        private void EndRound(bool byTime)
        {
            EndedByTime = byTime;
            RoundOutcome = Compare(
                Fight.Fighter.Health * Fight.Opponent.Data.Health,
                Fight.Opponent.Health * Fight.Fighter.Data.Health);
            if (RoundOutcome != MatchOutcome.OpponentWins) FighterRounds++;
            if (RoundOutcome != MatchOutcome.FighterWins) OpponentRounds++;
            if (Math.Max(FighterRounds, OpponentRounds) >= RoundsToWin) Outcome = Compare(FighterRounds, OpponentRounds);

            Fight.Settle();
            Enter(MatchPhase.RoundOver);
        }

        private void StartRound()
        {
            Round++;
            TicksLeft = RoundTicks;
            RoundOutcome = MatchOutcome.Undecided;
            EndedByTime = false;
            RoundBegins = true;
            Fight.Reset();
            Fight.FillPowerOfBoth();
            Mind.Forget(Fight.Opponent);
            Enter(MatchPhase.Intro);
        }

        private void Enter(MatchPhase phase)
        {
            Phase = phase;
            PhaseTick = 0;
        }

        private static MatchOutcome Compare(int fighter, int opponent) =>
            fighter > opponent ? MatchOutcome.FighterWins
            : fighter < opponent ? MatchOutcome.OpponentWins
            : MatchOutcome.Draw;
    }
}
