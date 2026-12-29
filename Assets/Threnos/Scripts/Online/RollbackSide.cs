using System;
using System.Collections.Generic;
using Threnos.Combat;

namespace Threnos.Online
{
    /// <summary>
    /// One player's own copy of a match against somebody far away. Instead of waiting for the other's presses it guesses that they go
    /// on holding the same buttons, and when the real ones arrive and were different, it goes back and plays those ticks again.
    /// It waits only when it is too far ahead of what it knows. Every tick: <see cref="Receive"/> what arrived,
    /// <see cref="Advance"/>, then <see cref="Write"/> and send. The picture and the sound take one tick each time <see cref="Advance"/> played one,
    /// and never see the ticks that are played again: the events of the fight are then those that were not shown yet.
    /// </summary>
    public sealed class RollbackSide
    {
        /// <summary>So many ticks at most are played on a guess, and so many at most are played again. A quarter of a second, because
        /// mobile data often holds everything back for about so long, and a fight that stands still is worse than a late correction.</summary>
        public const int MostGuessedTicks = CombatClock.TicksPerSecond / 4;

        public const int MostInputDelay = 8;

        /// <summary>Presses are remembered for this many ticks. Both sides together are never further apart than about half of it.</summary>
        private const int Memory = PressPacket.MostPresses;

        private const int Nothing = int.MaxValue;

        private readonly int _inputDelay;
        private readonly FighterInput[] _own = new FighterInput[Memory];
        private readonly FighterInput[] _others = new FighterInput[Memory];

        /// <summary>What the other side was thought to press when a tick was last played.</summary>
        private readonly FighterInput[] _assumed = new FighterInput[Memory];
        private readonly SavedMoment[] _saved = new SavedMoment[MostGuessedTicks + 1];
        private readonly ShownEvents _events = new ShownEvents();
        private readonly List<CombatEvent> _none = new List<CombatEvent>();
        private readonly ShownFrames _fighterFrames = new ShownFrames();
        private readonly ShownFrames _opponentFrames = new ShownFrames();
        private readonly ShownFrames _phaseTicks = new ShownFrames();
        private readonly Pace _pace = new Pace();
        private int _confirmedByOther;

        /// <summary>The newest that was heard of the other side: how many ticks it had played, and how far ahead it saw itself.</summary>
        private int _otherTick;
        private int _otherLead;

        /// <summary>This side's presses are known up to here. Those after the end of the match are never sent.</summary>
        private int _ownTicks;
        private int _firstWrongTick = Nothing;
        private bool _wasShown = true;

        /// <param name="own">Whom this player plays. In <see cref="Match"/> they are always the fighter.</param>
        /// <param name="isFirst">Who comes first in the order of play. True on exactly one of the two devices.</param>
        /// <param name="inputDelay">A press counts this many ticks later, on both sides. That much less has to be guessed.</param>
        /// <param name="withEntrance">Whether both walk in before the first round. The same on both sides.</param>
        public RollbackSide(FighterData own, FighterData other, bool isFirst, int inputDelay, bool withEntrance = false)
        {
            if (inputDelay < 0 || inputDelay > MostInputDelay)
                throw new ArgumentOutOfRangeException(nameof(inputDelay), inputDelay, $"From 0 to {MostInputDelay} ticks.");

            // Always a new match: one that was played before keeps remains that the other side may not have.
            Match = new Match(own, other, isSecond: !isFirst);
            if (withEntrance) Match.Restart(asPractice: false, withEntrance: true);
            _inputDelay = inputDelay;
            _ownTicks = inputDelay;
            for (var i = 0; i < _saved.Length; i++) _saved[i] = new SavedMoment();
        }

        /// <summary>As this side knows it now. The newest ticks may still change.</summary>
        public Match Match { get; }

        public Agreement Agreement { get; } = new Agreement();

        /// <summary>How many ticks were played, so also the number of the next one, counted from 0.</summary>
        public int Tick { get; private set; }

        /// <summary>The other side's presses are known for all ticks before this one.</summary>
        public int KnownTicks { get; private set; }

        /// <summary>Ticks before this one can no longer change.</summary>
        public int FinalTicks => Math.Min(Tick, KnownTicks);

        /// <summary>How many ticks the last <see cref="Advance"/> played again, 0 when the guess was right.</summary>
        public int TicksPlayedAgain { get; private set; }

        /// <summary>How far the own fighter stood from where they should have, when the last wrong guess was put right: where they were
        /// shown minus where they are now. The picture can lead them there softly instead of letting them jump.</summary>
        public GroundPosition FighterHop { get; private set; }

        /// <summary>The same for the other one.</summary>
        public GroundPosition OpponentHop { get; private set; }

        /// <summary>How many events were shown so far that did not happen after all.</summary>
        public int FalseEvents => _events.False;

        /// <summary>The match is over, and nothing that is still on its way can change that. From here on neither side needs the other,
        /// so it goes on without waiting: the winner still stands and breathes.</summary>
        public bool IsOver { get; private set; }

        /// <summary>How long a packet needs to the other side and back, in ticks. 0 until it is known.</summary>
        public int RoundTrip => _pace.RoundTrip;

        /// <summary>How many ticks were left out to stay level with the other side.</summary>
        public int TicksHeldBack { get; private set; }

        /// <summary>Too far ahead of the other side, or both no longer have the same match.</summary>
        public bool MustWait => Agreement.IsBroken || (!IsOver && Tick - KnownTicks >= MostGuessedTicks);

        /// <summary>Corrects what was guessed wrong, then plays one new tick if it does not have to wait.</summary>
        /// <returns>False when it waited. The presses were not used then: hand them in again.</returns>
        public bool Advance(in FighterInput own)
        {
            // What was put right while it waited is still to be shown.
            if (_wasShown) FighterHop = OpponentHop = default;
            Correct();
            var plays = !MustWait && !HoldsBack();
            if (plays)
            {
                if (!IsOver)
                {
                    _own[_ownTicks % Memory] = own;
                    _ownTicks++;
                }

                PlayNext();
                ShowOnlyNew();
            }
            else
            {
                ShowNothing();
            }

            _wasShown = plays;
            CheckOnceASecond();
            IsOver |= Match.Phase == MatchPhase.MatchOver && Tick - Match.PhaseTick <= KnownTicks;
            return plays;
        }

        public void Receive(PressPacket packet)
        {
            // Packets can overtake each other, so an old one may come last.
            _confirmedByOther = Math.Clamp(packet.KnownTicks, _confirmedByOther, _ownTicks);
            var otherTick = packet.FirstTick + packet.Count - _inputDelay;
            if (otherTick > _otherTick) (_otherTick, _otherLead) = (otherTick, packet.Lead);
            for (var i = Math.Max(0, KnownTicks - packet.FirstTick); i < packet.Count; i++) Learn(packet.FirstTick + i, packet.PressAt(i));
            Agreement.Hear(packet, Match);
        }

        public void Write(PressPacket into)
        {
            into.Begin(_confirmedByOther, KnownTicks, Agreement.CheckTick, Agreement.Checksum, Tick - _otherTick);
            for (var tick = _confirmedByOther; tick < _ownTicks; tick++) into.Add(_own[tick % Memory]);
            Agreement.Write(into);
        }

        private bool HoldsBack()
        {
            // Before the first word of the other side there is nothing to compare with.
            if (_otherTick == 0 || IsOver || !_pace.HoldsBack(Tick - _otherTick, _otherLead)) return false;

            TicksHeldBack++;
            return true;
        }

        private void Learn(int tick, in FighterInput press)
        {
            // Neither happens between two honest sides.
            if (tick != KnownTicks || tick >= Tick + Memory - MostGuessedTicks) return;

            _others[tick % Memory] = press;
            KnownTicks++;
            var assumed = _assumed[tick % Memory];
            if (tick < Tick && (assumed.Held != press.Held || assumed.Pressed != press.Pressed)) _firstWrongTick = Math.Min(_firstWrongTick, tick);
        }

        private void Correct()
        {
            TicksPlayedAgain = 0;
            // After the end of the match, presses do nothing any more.
            if (_firstWrongTick == Nothing || Agreement.IsBroken || IsOver) return;

            var end = Tick;
            var (fighter, opponent) = (Match.Fight.Fighter.Position, Match.Fight.Opponent.Position);
            TicksPlayedAgain = end - _firstWrongTick;
            Tick = _firstWrongTick;
            _firstWrongTick = Nothing;
            _events.GoBackTo(Tick);
            Match.Restore(_saved[Tick % _saved.Length]);
            while (Tick < end) PlayNext();
            FighterHop = Hop(FighterHop, fighter, Match.Fight.Fighter.Position);
            OpponentHop = Hop(OpponentHop, opponent, Match.Fight.Opponent.Position);
        }

        private static GroundPosition Hop(GroundPosition before, GroundPosition shown, GroundPosition right) =>
            new GroundPosition(before.X + shown.X - right.X, before.Z + shown.Z - right.Z);

        private void PlayNext()
        {
            Match.Save(_saved[Tick % _saved.Length]);
            var own = IsOver ? default : _own[Tick % Memory];
            var other = Tick < KnownTicks ? _others[Tick % Memory] : Guess();
            _assumed[Tick % Memory] = other;
            Match.Tick(own, other);
            _events.Record(Tick, Match.Fight.Events);
            Record(_fighterFrames, Match.Fight.Fighter);
            Record(_opponentFrames, Match.Fight.Opponent);
            _phaseTicks.Record(Tick, (int)Match.Phase, null, Match.PhaseTick);
            Tick++;
        }

        /// <summary>Whoever is hit has no move, but the one that hit them.</summary>
        private void Record(ShownFrames frames, FighterState side) =>
            frames.Record(Tick, (int)side.Action, side.Move ?? side.HitBy, side.Frame);

        /// <summary>Nothing is lost: what was found while waiting is shown with the next tick.</summary>
        private void ShowNothing()
        {
            Match.Fight.ReportInstead(_none);
            Match.Fight.Fighter.FramesUnseen = Match.Fight.Opponent.FramesUnseen = Match.PhaseTicksUnseen = -1;
        }

        private void ShowOnlyNew()
        {
            var shown = Tick - 1;
            Match.Fight.ReportInstead(_events.TakeNew(FinalTicks));
            Match.Fight.Fighter.FramesUnseen = _fighterFrames.Show(shown);
            Match.Fight.Opponent.FramesUnseen = _opponentFrames.Show(shown);
            Match.PhaseTicksUnseen = _phaseTicks.Show(shown);
        }

        /// <summary>People hold a direction for many ticks and press a button on one, so the best guess is that nothing changes.</summary>
        private FighterInput Guess() =>
            KnownTicks == 0 ? default : new FighterInput(_others[(KnownTicks - 1) % Memory].Held, FighterButtons.None);

        private void CheckOnceASecond()
        {
            // The start of a tick is final when all ticks before it are.
            var next = Agreement.NextCheck;
            if (!Agreement.IsBroken && next < Tick && (next <= KnownTicks || IsOver)) Agreement.Check(next, _saved[next % _saved.Length]);
        }
    }
}
