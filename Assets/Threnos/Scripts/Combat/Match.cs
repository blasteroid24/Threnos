using System;

namespace Threnos.Combat
{
    /// <summary>
    /// Rounds against the dummy. The first side to win two rounds wins. A round ends when one side has no health left, or
    /// when the time runs out: then the side with the larger share of its health wins. Equal shares give both the round.
    /// Every round starts with full health and full power.
    /// </summary>
    public sealed class Match
    {
        public const int RoundTicks = 60 * CombatClock.TicksPerSecond;
        public const int RoundsToWin = 2;
        public const int IntroTicks = 90;
        public const int RoundOverTicks = 150;

        public Match(FighterData fighter)
        {
            Fight = new TrainingFight(fighter, dummyRefills: false);
            Restart();
        }

        public TrainingFight Fight { get; }
        public MatchPhase Phase { get; private set; }

        /// <summary>Ticks spent in the current phase.</summary>
        public int PhaseTick { get; private set; }

        /// <summary>Counted from 1.</summary>
        public int Round { get; private set; }

        public int TicksLeft { get; private set; }
        public int FighterRounds { get; private set; }
        public int DummyRounds { get; private set; }
        public MatchOutcome RoundOutcome { get; private set; }
        public MatchOutcome Outcome { get; private set; }
        public bool EndedByTime { get; private set; }

        /// <summary>True on the tick that puts both sides back for a new round.</summary>
        public bool RoundBegins { get; private set; }

        /// <summary>Whether winning this round wins the match, whoever does it.</summary>
        public bool IsFinalRound => FighterRounds == RoundsToWin - 1 && DummyRounds == RoundsToWin - 1;

        /// <summary>Rounded up, so it shows 0 only when the time is really over.</summary>
        public int SecondsLeft => (TicksLeft + CombatClock.TicksPerSecond - 1) / CombatClock.TicksPerSecond;

        public void Restart()
        {
            Round = 0;
            FighterRounds = 0;
            DummyRounds = 0;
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
            Fight.Tick(TicksLeft > 0 ? input : default);

            // The finisher plays to its end, and stops the clock, so it is never cut off.
            if (Fight.Fighter.Action == FighterAction.Finisher) return;

            if (Fight.Fighter.Health == 0 || Fight.Dummy.Health == 0)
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
            if (TicksLeft == 0 && Fight.Fighter.Action != FighterAction.Attack) EndRound(byTime: true);
        }

        private void EndRound(bool byTime)
        {
            EndedByTime = byTime;
            RoundOutcome = Compare(
                Fight.Fighter.Health * DummyState.MostHealth, Fight.Dummy.Health * Fight.Fighter.Data.Health);
            if (RoundOutcome != MatchOutcome.DummyWins) FighterRounds++;
            if (RoundOutcome != MatchOutcome.FighterWins) DummyRounds++;
            if (Math.Max(FighterRounds, DummyRounds) >= RoundsToWin) Outcome = Compare(FighterRounds, DummyRounds);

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
            Fight.FillPower();
            Enter(MatchPhase.Intro);
        }

        private void Enter(MatchPhase phase)
        {
            Phase = phase;
            PhaseTick = 0;
        }

        private static MatchOutcome Compare(int fighter, int dummy) =>
            fighter > dummy ? MatchOutcome.FighterWins
            : fighter < dummy ? MatchOutcome.DummyWins
            : MatchOutcome.Draw;
    }
}
