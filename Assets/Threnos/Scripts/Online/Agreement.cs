using System.Collections.Generic;
using Threnos.Combat;

namespace Threnos.Online
{
    /// <summary>
    /// Compares the match of this side with that of the other one, once a second, by checksum. Only ticks that can no longer change are
    /// compared. When the two differ, both sides stop and send each other the whole match of that tick, to write down what differs.
    /// </summary>
    public sealed class Agreement
    {
        public const int TicksBetweenChecks = CombatClock.TicksPerSecond;

        private readonly SavedMoment _moment = new SavedMoment();
        private int _otherTick;
        private ulong _otherChecksum;

        /// <summary>The start of this tick was checked last. 0 before the first time.</summary>
        public int CheckTick { get; private set; }

        public ulong Checksum { get; private set; }

        /// <summary>The last check in which both sides were the same.</summary>
        public int LastEqualTick { get; private set; }

        /// <summary>The start of the tick at which the two sides were found to differ, or 0.</summary>
        public int BrokenAtTick { get; private set; }

        public bool IsBroken => BrokenAtTick != 0;

        /// <summary>Every number that differs, in words, this side's first. Null until the other side has sent its match.</summary>
        public IReadOnlyList<string> Differences { get; private set; }

        internal int NextCheck => CheckTick + TicksBetweenChecks;

        internal void Check(int tick, SavedMoment moment)
        {
            _moment.CopyFrom(moment);
            CheckTick = tick;
            Checksum = moment.ComputeChecksum();
            Compare();
        }

        /// <param name="match">Of this side. It is taken to the tick of the check for a moment, because a saved row has no names.</param>
        internal void Hear(PressPacket packet, Match match)
        {
            if (packet.CheckTick > _otherTick)
            {
                _otherTick = packet.CheckTick;
                _otherChecksum = packet.Checksum;
                Compare();
            }

            if (!IsBroken || Differences != null || packet.Moment == null || packet.CheckTick != BrokenAtTick) return;

            var (now, named) = (new SavedMoment(), new SavedMoment(withNames: true));
            match.Save(now);
            match.Restore(_moment);
            match.Save(named);
            match.Restore(now);
            Differences = named.DifferencesTo(packet.Moment);
        }

        internal void Write(PressPacket into)
        {
            if (IsBroken) into.Attach(_moment);
        }

        private void Compare()
        {
            // Whoever is behind compares as soon as it gets there.
            if (IsBroken || CheckTick == 0 || CheckTick != _otherTick) return;

            if (Checksum == _otherChecksum) LastEqualTick = CheckTick;
            else BrokenAtTick = CheckTick;
        }
    }
}
