using System;

namespace Threnos.Online
{
    /// <summary>
    /// Writes whole numbers into a packet and reads them out again. Small ones take one byte. What comes in was sent by a stranger, so
    /// reading never fails with an exception: whatever does not make sense sets <see cref="IsFaulty"/>, and the packet is thrown away.
    /// </summary>
    internal sealed class PacketBytes
    {
        /// <summary>More does not fit into one packet of the internet, with everything the relay adds to it.</summary>
        public const int MostBytes = 1200;

        private const int BitsPerByte = 7;
        private const byte MoreFollows = 0x80;
        private const int LastShift = 63;

        public byte[] Bytes { get; } = new byte[MostBytes];

        /// <summary>How many bytes were written, or arrived.</summary>
        public int Count { get; private set; }

        /// <summary>Too much was written, or nonsense was read.</summary>
        public bool IsFaulty { get; private set; }

        public bool IsAtEnd => _next == Count;

        private int _next;

        public void BeginWriting()
        {
            Count = 0;
            IsFaulty = false;
        }

        public void BeginReading(int count)
        {
            Count = count;
            _next = 0;
            IsFaulty = false;
        }

        public void Write(ulong value)
        {
            while (value >= MoreFollows)
            {
                WriteByte((byte)(value | MoreFollows));
                value >>= BitsPerByte;
            }

            WriteByte((byte)value);
        }

        /// <summary>Also for numbers below zero.</summary>
        public void WriteSigned(int value) => Write((uint)((value << 1) ^ (value >> 31)));

        public ulong Read()
        {
            var value = 0UL;
            for (var shift = 0; shift <= LastShift; shift += BitsPerByte)
            {
                if (_next == Count) break;

                var part = Bytes[_next++];
                value |= (ulong)(part & ~MoreFollows) << shift;
                if ((part & MoreFollows) == 0) return value;
            }

            IsFaulty = true;
            return 0;
        }

        /// <param name="most">Anything above it is nonsense.</param>
        public int Read(int most)
        {
            var value = Read();
            if (value <= (ulong)most) return (int)value;

            IsFaulty = true;
            return 0;
        }

        public int ReadSigned()
        {
            var value = Read();
            if (value > uint.MaxValue) IsFaulty = true;
            return (int)((uint)value >> 1) ^ -(int)(value & 1);
        }

        private void WriteByte(byte value)
        {
            if (Count == MostBytes) IsFaulty = true;
            else Bytes[Count++] = value;
        }
    }
}
