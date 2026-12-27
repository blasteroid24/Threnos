using System;
using System.Collections.Generic;
using Threnos.Combat;
using Threnos.Online;

namespace Threnos.Tests
{
    /// <summary>Two ends of a made-up bad connection that carries bytes, as the real one does. See <see cref="SlowLine"/>.</summary>
    internal sealed class ByteLine : ILine
    {
        private readonly LineQuality _quality;
        private readonly SeededRandom _random;
        private readonly List<(int Due, byte[] Bytes)> _arriving = new List<(int, byte[])>();
        private ByteLine _otherEnd;

        private ByteLine(LineQuality quality, int seed)
        {
            _quality = quality;
            _random = new SeededRandom(seed);
        }

        public int Now { get; set; }

        /// <summary>Nothing arrives any more, and nobody says so.</summary>
        public bool IsSilent { get; set; }

        public int LongestPacket { get; private set; }

        public bool IsOpen { get; set; } = true;

        public static (ByteLine One, ByteLine Other) Pair(LineQuality quality, int seed)
        {
            var (one, other) = (new ByteLine(quality, 2 * seed + 1), new ByteLine(quality, 2 * seed + 2));
            (one._otherEnd, other._otherEnd) = (other, one);
            return (one, other);
        }

        public void Send(byte[] bytes, int count)
        {
            LongestPacket = Math.Max(LongestPacket, count);
            if (IsSilent || _random.Chance(_quality.LostPercent)) return;

            Throw(bytes.AsSpan(0, count).ToArray(), Now + _quality.Delay + _random.Next(_quality.Unevenness + 1));
        }

        /// <summary>For packets that nobody honest would send.</summary>
        public void Throw(byte[] bytes, int due) => _otherEnd._arriving.Add((due, bytes));

        public int Receive(byte[] into)
        {
            for (var i = 0; i < _arriving.Count; i++)
            {
                var (due, bytes) = _arriving[i];
                if (due > Now) continue;

                _arriving.RemoveAt(i);
                bytes.CopyTo(into, 0);
                return bytes.Length;
            }

            return 0;
        }
    }
}
