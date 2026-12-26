using System;

namespace Threnos.Combat
{
    /// <summary>
    /// Rounds between two fighters. The first side to win two rounds wins. A round ends when one side has no health left, or
    /// when the time runs out: then the side with the larger share of its health wins. Equal shares give both the round.
    /// Every round starts with full health and full power. As practice it is one round without end: no clock, the player's power
    /// stays full, and whoever was hurt is whole again a second later.
    /// </summary>
    public sealed class Match
    {
        public const int RoundTicks = 60 * CombatClock.TicksPerSecond;
        public const int RoundsToWin = 2;
        public const int IntroTicks = 90;
        public const int RoundOverTicks = 150;

        /// <summary>In practice: this long after the last hit, health is full again.</summary>
        public const int HealTicks = CombatClock.TicksPerSecond;

        private int _fighterCalm;
        private int _opponentCalm;
        private int _fighterLost;
        private int _opponentLost;

        /// <param name="mind">Plays the opponent.</param>
        public Match(FighterData fighter, FighterData opponent, OpponentMind mind)
            : this(fighter, opponent, isAlone: true, mind)
        {
        }

        /// <summary>Between two people. Call <see cref="Tick(in FighterInput, in FighterInput)"/> with the presses of both.</summary>
        public Match(FighterData fighter, FighterData opponent)
            : this(fighter, opponent, isAlone: false, null)
        {
        }

        private Match(FighterData fighter, FighterData opponent, bool isAlone, OpponentMind mind)
        {
            if (isAlone && mind == null) throw new ArgumentNullException(nameof(mind));

            Mind = mind;
            Fight = Fight.Duel(fighter, opponent);
            Restart();
        }

        public Fight Fight { get; }

        /// <summary>Null between two people.</summary>
        public OpponentMind Mind { get; }

        /// <summary>For tests: the opponent only stands there.</summary>
        public bool OpponentRests { get; set; }

        public bool IsPractice { get; private set; }

        public MatchPhase Phase { get; private set; }

        /// <summary>Ticks spent in the current phase.</summary>
        public int PhaseTick { get; private set; }

        /// <summary>How many ticks of the phase right before this one were not shown yet, as in <see cref="FighterState.FramesUnseen"/>.</summary>
        internal int PhaseTicksUnseen { get; set; }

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

        public void Restart() => Restart(IsPractice);

        public void Restart(bool asPractice)
        {
            IsPractice = asPractice;
            Fight.SetEndless(asPractice);
            Round = 0;
            FighterRounds = 0;
            OpponentRounds = 0;
            Outcome = MatchOutcome.Undecided;
            StartRound();
        }

        /// <summary>One tick against the computer.</summary>
        public void Tick(in FighterInput fighter)
        {
            if (Mind == null) throw new InvalidOperationException("Between two people, a tick needs the presses of both.");

            Tick(fighter, MindPlays ? Mind.Decide(Fight.Opponent) : default);
        }

        /// <summary>One tick with the presses of both sides.</summary>
        public void Tick(in FighterInput fighter, in FighterInput opponent)
        {
            RoundBegins = false;
            PhaseTick++;
            switch (Phase)
            {
                case MatchPhase.Intro:
                    if (PhaseTick == IntroTicks) Enter(MatchPhase.Fighting);
                    break;
                case MatchPhase.Fighting when IsPractice:
                    RunPractice(fighter, opponent);
                    break;
                case MatchPhase.Fighting:
                    RunRound(fighter, opponent);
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

        /// <summary>For the announcer and the like: true once, also when that tick of the phase itself was never shown.</summary>
        public bool JustReached(int phaseTick) => phaseTick <= PhaseTick && phaseTick >= PhaseTick - PhaseTicksUnseen;

        /// <summary>Saves everything that can change, to come back to this tick later.</summary>
        public void Save(SavedMoment into)
        {
            into.BeginSaving();
            SaveOrRestore(into);
            into.End();
        }

        /// <summary>Goes back to a saved tick of this match, or of another one with the same fighters. The same presses then lead to
        /// the same match again.</summary>
        public void Restore(SavedMoment from)
        {
            from.BeginRestoring();
            SaveOrRestore(from);
            from.End();
        }

        private bool MindPlays => !OpponentRests && Phase == MatchPhase.Fighting && (IsPractice || TicksLeft > 0);

        private void SaveOrRestore(SavedMoment moment)
        {
            Phase = (MatchPhase)moment.Keep((int)Phase, nameof(Phase));
            PhaseTick = moment.Keep(PhaseTick, nameof(PhaseTick));
            Round = moment.Keep(Round, nameof(Round));
            TicksLeft = moment.Keep(TicksLeft, nameof(TicksLeft));
            FighterRounds = moment.Keep(FighterRounds, nameof(FighterRounds));
            OpponentRounds = moment.Keep(OpponentRounds, nameof(OpponentRounds));
            RoundOutcome = (MatchOutcome)moment.Keep((int)RoundOutcome, nameof(RoundOutcome));
            Outcome = (MatchOutcome)moment.Keep((int)Outcome, nameof(Outcome));
            EndedByTime = moment.Keep(EndedByTime, nameof(EndedByTime));
            RoundBegins = moment.Keep(RoundBegins, nameof(RoundBegins));
            IsPractice = moment.Keep(IsPractice, nameof(IsPractice));
            OpponentRests = moment.Keep(OpponentRests, nameof(OpponentRests));
            _fighterCalm = moment.Keep(_fighterCalm, nameof(_fighterCalm));
            _opponentCalm = moment.Keep(_opponentCalm, nameof(_opponentCalm));
            _fighterLost = moment.Keep(_fighterLost, nameof(_fighterLost));
            _opponentLost = moment.Keep(_opponentLost, nameof(_opponentLost));
            Fight.SaveOrRestore(moment);
            if (Mind == null) return;

            moment.Enter(nameof(Mind));
            Mind.SaveOrRestore(moment, Fight.Opponent);
            moment.Leave();
        }

        private void RunPractice(in FighterInput fighter, in FighterInput opponent)
        {
            Fight.Tick(fighter, opponent);
            Fight.FillPower();
            HealAfterCalm(Fight.Fighter, ref _fighterCalm, ref _fighterLost);
            HealAfterCalm(Fight.Opponent, ref _opponentCalm, ref _opponentLost);
        }

        private static void HealAfterCalm(FighterState side, ref int calm, ref int lost)
        {
            // A hit counts even when it takes nothing, because the last point of health is never lost.
            var lostNow = side.TotalDamage + side.Data.Health - side.Health;
            calm = lostNow == lost ? calm + 1 : 0;
            lost = lostNow;
            if (calm >= HealTicks && side.Action != FighterAction.Caught) side.Heal();
        }

        private void RunRound(in FighterInput fighter, in FighterInput opponent)
        {
            if (TicksLeft == 0) Fight.Tick(default);
            else Fight.Tick(fighter, opponent);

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
            Mind?.Forget(Fight.Opponent);
            _fighterCalm = _opponentCalm = _fighterLost = _opponentLost = 0;
            Enter(IsPractice ? MatchPhase.Fighting : MatchPhase.Intro);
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
