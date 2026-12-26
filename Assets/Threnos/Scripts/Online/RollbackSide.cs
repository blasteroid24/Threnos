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
        /// <summary>So many ticks at most are played on a guess, and so many at most are played again.</summary>
        public const int MostGuessedTicks = 8;

        public const int MostInputDelay = 8;

        /// <summary>Presses are remembered for this many ticks. Both sides together are never further apart than about half of it.</summary>
        private const int Memory = PressPacket.MostPresses;

        private const int Nothing = int.MaxValue;

        private readonly bool _playsFighter;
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
        private int _confirmedByOther;
        private int _firstWrongTick = Nothing;

        /// <param name="playsFighter">Whether this player is the first side of the match. It is the same one on both devices.</param>
        /// <param name="inputDelay">A press counts this many ticks later, on both sides. That much less has to be guessed.</param>
        public RollbackSide(FighterData fighter, FighterData opponent, bool playsFighter, int inputDelay)
        {
            if (inputDelay < 0 || inputDelay > MostInputDelay)
                throw new ArgumentOutOfRangeException(nameof(inputDelay), inputDelay, $"From 0 to {MostInputDelay} ticks.");

            // Always a new match: one that was played before keeps remains that the other side may not have.
            Match = new Match(fighter, opponent);
            _playsFighter = playsFighter;
            _inputDelay = inputDelay;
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

        /// <summary>How many events were shown so far that did not happen after all.</summary>
        public int FalseEvents => _events.False;

        /// <summary>Too far ahead of the other side, or both no longer have the same match.</summary>
        public bool MustWait => Agreement.IsBroken || Tick - KnownTicks >= MostGuessedTicks;

        /// <summary>Corrects what was guessed wrong, then plays one new tick if it does not have to wait.</summary>
        /// <returns>False when it waited. The presses were not used then: hand them in again.</returns>
        public bool Advance(in FighterInput own)
        {
            Correct();
            var plays = !MustWait;
            if (plays)
            {
                _own[(Tick + _inputDelay) % Memory] = own;
                PlayNext();
                ShowOnlyNew();
            }
            else
            {
                ShowNothing();
            }

            CheckOnceASecond();
            return plays;
        }

        public void Receive(PressPacket packet)
        {
            // Packets can overtake each other, so an old one may come last.
            _confirmedByOther = Math.Max(_confirmedByOther, packet.KnownTicks);
            for (var i = Math.Max(0, KnownTicks - packet.FirstTick); i < packet.Count; i++) Learn(packet.FirstTick + i, packet.PressAt(i));
            Agreement.Hear(packet, Match);
        }

        public void Write(PressPacket into)
        {
            into.Begin(_confirmedByOther, KnownTicks, Agreement.CheckTick, Agreement.Checksum);
            for (var tick = _confirmedByOther; tick < Tick + _inputDelay; tick++) into.Add(_own[tick % Memory]);
            Agreement.Write(into);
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
            if (_firstWrongTick == Nothing || Agreement.IsBroken) return;

            var end = Tick;
            TicksPlayedAgain = end - _firstWrongTick;
            Tick = _firstWrongTick;
            _firstWrongTick = Nothing;
            _events.GoBackTo(Tick);
            Match.Restore(_saved[Tick % _saved.Length]);
            while (Tick < end) PlayNext();
        }

        private void PlayNext()
        {
            Match.Save(_saved[Tick % _saved.Length]);
            var own = _own[Tick % Memory];
            var other = Tick < KnownTicks ? _others[Tick % Memory] : Guess();
            _assumed[Tick % Memory] = other;
            if (_playsFighter) Match.Tick(own, other);
            else Match.Tick(other, own);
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
            if (!Agreement.IsBroken && next < Tick && next <= KnownTicks) Agreement.Check(next, _saved[next % _saved.Length]);
        }
    }
}
