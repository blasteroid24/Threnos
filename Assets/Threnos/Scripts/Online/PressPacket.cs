using System;
using Threnos.Combat;

namespace Threnos.Online
{
    /// <summary>
    /// What one side tells the other on every tick. It holds all presses that the other side has not confirmed yet, not only the newest
    /// one, so a lost packet costs a tick and nothing has to be asked for again. Make a few and reuse them.
    /// </summary>
    public sealed class PressPacket
    {
        public const int MostPresses = 64;

        private readonly FighterInput[] _presses = new FighterInput[MostPresses];
        private SavedMoment _moment;

        /// <summary>The tick of the first press in here.</summary>
        public int FirstTick { get; private set; }

        public int Count { get; private set; }

        /// <summary>The sender has the receiver's presses of all ticks before this one.</summary>
        public int KnownTicks { get; private set; }

        /// <summary>The start of this tick is what <see cref="Checksum"/> is of. 0 when there is none yet.</summary>
        public int CheckTick { get; private set; }

        public ulong Checksum { get; private set; }

        /// <summary>The whole match at <see cref="CheckTick"/>. Only after the two sides disagreed, to find out about what; otherwise null.</summary>
        public SavedMoment Moment { get; private set; }

        public FighterInput PressAt(int index) =>
            index < Count ? _presses[index] : throw new ArgumentOutOfRangeException(nameof(index));

        public void CopyFrom(PressPacket other)
        {
            Begin(other.FirstTick, other.KnownTicks, other.CheckTick, other.Checksum);
            for (var i = 0; i < other.Count; i++) Add(other._presses[i]);
            if (other.Moment != null) Attach(other.Moment);
        }

        internal void Begin(int firstTick, int knownTicks, int checkTick, ulong checksum)
        {
            FirstTick = firstTick;
            Count = 0;
            KnownTicks = knownTicks;
            CheckTick = checkTick;
            Checksum = checksum;
            Moment = null;
        }

        internal void Add(in FighterInput press)
        {
            if (Count == MostPresses) throw new InvalidOperationException("The other side is further behind than can happen.");

            _presses[Count++] = press;
        }

        internal void Attach(SavedMoment moment)
        {
            _moment ??= new SavedMoment();
            _moment.CopyFrom(moment);
            Moment = _moment;
        }
    }
}
