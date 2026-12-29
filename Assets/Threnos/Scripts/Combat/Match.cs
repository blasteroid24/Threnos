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
        public const int EntranceTicks = 244;
        public const int IntroTicks = 90;
        public const int RoundOverTicks = 150;

        /// <summary>In practice: this long after the last hit, health is full again.</summary>
        public const int HealTicks = CombatClock.TicksPerSecond;

        /// <summary>Whether the opponent is the first in the order of play. What is counted below goes by that order, so that it is the same
        /// on both devices of an online match.</summary>
        private readonly bool _isSecond;
        private readonly SideTally _firstTally = new SideTally();
        private readonly SideTally _secondTally = new SideTally();
        private int _firstRounds;
        private int _secondRounds;
        private MatchOutcome _roundOutcome;
        private MatchOutcome _outcome;
        private int _firstCalm;
        private int _secondCalm;
        private int _firstLost;
        private int _secondLost;
        private bool _hasWalkedIn;

        /// <param name="mind">Plays the opponent.</param>
        public Match(FighterData fighter, FighterData opponent, OpponentMind mind)
            : this(fighter, opponent, isAlone: true, mind, isSecond: false)
        {
        }

        /// <summary>Between two people. Call <see cref="Tick(in FighterInput, in FighterInput)"/> with the presses of both.</summary>
        /// <param name="isSecond">On two devices, true on one of them. There the two fighters are given the other way around, and still
        /// both have the same match: each player is the <see cref="Combat.Fight.Fighter"/> on their own device.</param>
        public Match(FighterData fighter, FighterData opponent, bool isSecond = false)
            : this(fighter, opponent, isAlone: false, null, isSecond)
        {
        }

        private Match(FighterData fighter, FighterData opponent, bool isAlone, OpponentMind mind, bool isSecond)
        {
            if (isAlone && mind == null) throw new ArgumentNullException(nameof(mind));

            Mind = mind;
            _isSecond = isSecond;
            Fight = Fight.Duel(fighter, opponent, isSecond);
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

        /// <summary>Until the first round may be fought, for a match that both walk into. The announcement of that round belongs to it: they take
        /// their stance meanwhile. Otherwise 0.</summary>
        public int OpeningTicksLeft => Phase switch
        {
            MatchPhase.Entrance => EntranceTicks - PhaseTick + IntroTicks,
            MatchPhase.Intro when _hasWalkedIn => IntroTicks - PhaseTick,
            _ => 0,
        };

        /// <summary>How many ticks of the phase right before this one were not shown yet, as in <see cref="FighterState.FramesUnseen"/>.</summary>
        internal int PhaseTicksUnseen { get; set; }

        /// <summary>Counted from 1.</summary>
        public int Round { get; private set; }

        public int TicksLeft { get; private set; }
        public int FighterRounds => _isSecond ? _secondRounds : _firstRounds;
        public int OpponentRounds => _isSecond ? _firstRounds : _secondRounds;
        public MatchOutcome RoundOutcome => SeenFromHere(_roundOutcome);
        public MatchOutcome Outcome => SeenFromHere(_outcome);
        public bool EndedByTime { get; private set; }

        /// <summary>What the player has done since the first round.</summary>
        public SideTally FighterTally => _isSecond ? _secondTally : _firstTally;

        public SideTally OpponentTally => _isSecond ? _firstTally : _secondTally;

        /// <summary>True on the tick that puts both sides back for a new round.</summary>
        public bool RoundBegins { get; private set; }

        /// <summary>Whether winning this round wins the match, whoever does it.</summary>
        public bool IsFinalRound => FighterRounds == RoundsToWin - 1 && OpponentRounds == RoundsToWin - 1;

        /// <summary>Rounded up, so it shows 0 only when the time is really over.</summary>
        public int SecondsLeft => (TicksLeft + CombatClock.TicksPerSecond - 1) / CombatClock.TicksPerSecond;

        public void Restart() => Restart(IsPractice);

        /// <param name="withEntrance">Whether both walk in before the first round. Practice starts at once either way.</param>
        public void Restart(bool asPractice, bool withEntrance = false)
        {
            IsPractice = asPractice;
            Fight.SetEndless(asPractice);
            Round = 0;
            _firstRounds = 0;
            _secondRounds = 0;
            _outcome = MatchOutcome.Undecided;
            _firstTally.Clear();
            _secondTally.Clear();
            Mind?.Meet(Fight.Opponent);
            StartRound();
            _hasWalkedIn = withEntrance && !asPractice;
            if (_hasWalkedIn) Enter(MatchPhase.Entrance);
        }

        /// <summary>Goes on to the announcement of the first round. Not for two people far apart: only one of the two devices would do it.</summary>
        public void SkipEntrance()
        {
            if (Phase != MatchPhase.Entrance) return;

            _hasWalkedIn = false;
            Enter(MatchPhase.Intro);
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
                case MatchPhase.Entrance:
                    if (PhaseTick == EntranceTicks) Enter(MatchPhase.Intro);
                    break;
                case MatchPhase.Intro:
                    if (PhaseTick < IntroTicks) break;
                    _hasWalkedIn = false;
                    Enter(MatchPhase.Fighting);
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
                    if (_outcome == MatchOutcome.Undecided) StartRound();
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

        private FighterState First => _isSecond ? Fight.Opponent : Fight.Fighter;

        private FighterState Second => _isSecond ? Fight.Fighter : Fight.Opponent;

        private bool MindPlays => !OpponentRests && Phase == MatchPhase.Fighting && (IsPractice || TicksLeft > 0);

        private void SaveOrRestore(SavedMoment moment)
        {
            Phase = (MatchPhase)moment.Keep((int)Phase, nameof(Phase));
            PhaseTick = moment.Keep(PhaseTick, nameof(PhaseTick));
            Round = moment.Keep(Round, nameof(Round));
            TicksLeft = moment.Keep(TicksLeft, nameof(TicksLeft));
            _firstRounds = moment.Keep(_firstRounds, nameof(_firstRounds));
            _secondRounds = moment.Keep(_secondRounds, nameof(_secondRounds));
            _roundOutcome = (MatchOutcome)moment.Keep((int)_roundOutcome, nameof(_roundOutcome));
            _outcome = (MatchOutcome)moment.Keep((int)_outcome, nameof(_outcome));
            EndedByTime = moment.Keep(EndedByTime, nameof(EndedByTime));
            RoundBegins = moment.Keep(RoundBegins, nameof(RoundBegins));
            IsPractice = moment.Keep(IsPractice, nameof(IsPractice));
            OpponentRests = moment.Keep(OpponentRests, nameof(OpponentRests));
            _firstCalm = moment.Keep(_firstCalm, nameof(_firstCalm));
            _secondCalm = moment.Keep(_secondCalm, nameof(_secondCalm));
            _firstLost = moment.Keep(_firstLost, nameof(_firstLost));
            _secondLost = moment.Keep(_secondLost, nameof(_secondLost));
            _hasWalkedIn = moment.Keep(_hasWalkedIn, nameof(_hasWalkedIn));
            moment.Enter(nameof(First));
            _firstTally.SaveOrRestore(moment);
            moment.Leave();
            moment.Enter(nameof(Second));
            _secondTally.SaveOrRestore(moment);
            moment.Leave();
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
            HealAfterCalm(First, ref _firstCalm, ref _firstLost);
            HealAfterCalm(Second, ref _secondCalm, ref _secondLost);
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
            _firstTally.Count(First, Fight);
            _secondTally.Count(Second, Fight);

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
            _roundOutcome = Compare(First.Health * Second.Data.Health, Second.Health * First.Data.Health);
            if (_roundOutcome != MatchOutcome.OpponentWins) _firstRounds++;
            if (_roundOutcome != MatchOutcome.FighterWins) _secondRounds++;
            if (Math.Max(_firstRounds, _secondRounds) >= RoundsToWin) _outcome = Compare(_firstRounds, _secondRounds);

            Fight.Settle();
            Enter(MatchPhase.RoundOver);
        }

        private void StartRound()
        {
            Round++;
            TicksLeft = RoundTicks;
            _roundOutcome = MatchOutcome.Undecided;
            EndedByTime = false;
            RoundBegins = true;
            Fight.Reset();
            Fight.FillPowerOfBoth();
            Mind?.Forget(Fight.Opponent);
            _firstCalm = _secondCalm = _firstLost = _secondLost = 0;
            Enter(IsPractice ? MatchPhase.Fighting : MatchPhase.Intro);
        }

        private void Enter(MatchPhase phase)
        {
            Phase = phase;
            PhaseTick = 0;
        }

        private static MatchOutcome Compare(int first, int second) =>
            first > second ? MatchOutcome.FighterWins
            : first < second ? MatchOutcome.OpponentWins
            : MatchOutcome.Draw;

        /// <summary>In the order of play, "fighter" is whoever is first.</summary>
        private MatchOutcome SeenFromHere(MatchOutcome outcome) => outcome switch
        {
            MatchOutcome.FighterWins when _isSecond => MatchOutcome.OpponentWins,
            MatchOutcome.OpponentWins when _isSecond => MatchOutcome.FighterWins,
            _ => outcome,
        };
    }
}
