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

        /// <summary>A whole day. No match is that long.</summary>
        private const int MostTicks = 24 * 60 * 60 * CombatClock.TicksPerSecond;

        private const FighterButtons AllButtons =
            FighterButtons.Directions | FighterButtons.Sidesteps | FighterButtons.Attacks | FighterButtons.Dashes;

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

        /// <summary>How many ticks the sender is ahead of what it has heard of the receiver.</summary>
        public int Lead { get; private set; }

        /// <summary>The whole match at <see cref="CheckTick"/>. Only after the two sides disagreed, to find out about what; otherwise null.</summary>
        public SavedMoment Moment { get; private set; }

        public FighterInput PressAt(int index) =>
            index < Count ? _presses[index] : throw new ArgumentOutOfRangeException(nameof(index));

        public void CopyFrom(PressPacket other)
        {
            Begin(other.FirstTick, other.KnownTicks, other.CheckTick, other.Checksum, other.Lead);
            for (var i = 0; i < other.Count; i++) Add(other._presses[i]);
            if (other.Moment != null) Attach(other.Moment);
        }

        internal void Begin(int firstTick, int knownTicks, int checkTick, ulong checksum, int lead)
        {
            FirstTick = firstTick;
            Count = 0;
            KnownTicks = knownTicks;
            CheckTick = checkTick;
            Checksum = checksum;
            Lead = lead;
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

        internal void WriteTo(PacketBytes bytes)
        {
            bytes.Write((ulong)FirstTick);
            bytes.Write((ulong)KnownTicks);
            bytes.WriteSigned(Lead);
            bytes.Write((ulong)CheckTick);
            // It says something new only once a second, but whoever missed it needs it again.
            if (CheckTick > 0) bytes.Write(Checksum);
            WritePresses(bytes);
            bytes.Write((ulong)(Moment?.Count ?? 0));
            for (var i = 0; Moment != null && i < Moment.Count; i++) bytes.WriteSigned(Moment.ValueAt(i));
        }

        /// <returns>False when it makes no sense. The packet holds nothing useful then.</returns>
        internal bool ReadFrom(PacketBytes bytes)
        {
            var firstTick = bytes.Read(MostTicks);
            var knownTicks = bytes.Read(MostTicks);
            var lead = bytes.ReadSigned();
            var checkTick = bytes.Read(MostTicks);
            Begin(firstTick, knownTicks, checkTick, checkTick > 0 ? bytes.Read() : 0, lead);
            if (Math.Abs((long)lead) > MostTicks) return false;

            ReadPresses(bytes);
            var numbers = bytes.Read(PacketBytes.MostBytes);
            if (numbers > 0 && !bytes.IsFaulty)
            {
                _moment ??= new SavedMoment();
                _moment.BeginSaving();
                for (var i = 0; i < numbers; i++) _moment.Keep(bytes.ReadSigned(), null);
                Moment = _moment;
            }

            return !bytes.IsFaulty && bytes.IsAtEnd;
        }

        /// <summary>Most presses are the same as the one before, so equal ones in a row are written once.</summary>
        private void WritePresses(PacketBytes bytes)
        {
            bytes.Write((ulong)Count);
            for (var i = 0; i < Count;)
            {
                var press = _presses[i];
                var end = i + 1;
                while (end < Count && _presses[end].Held == press.Held && _presses[end].Pressed == press.Pressed) end++;
                bytes.Write((ulong)(end - i));
                bytes.Write((ulong)press.Held);
                bytes.Write((ulong)press.Pressed);
                i = end;
            }
        }

        private void ReadPresses(PacketBytes bytes)
        {
            var count = bytes.Read(MostPresses);
            while (Count < count && !bytes.IsFaulty)
            {
                var equal = bytes.Read(count - Count);
                var press = new FighterInput((FighterButtons)bytes.Read((int)AllButtons), (FighterButtons)bytes.Read((int)AllButtons));
                for (var i = 0; i < equal; i++) Add(press);

                // Or a stranger could keep this going for ever.
                if (equal == 0) return;
            }
        }
    }
}
