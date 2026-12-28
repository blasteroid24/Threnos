using System;

namespace Threnos.Online
{
    /// <summary>
    /// How long something needs to the other device and back. Single packets are late, and a device that was away for a moment says
    /// nonsense, so it looks at those of the last seconds together.
    /// </summary>
    internal sealed class PingMeter
    {
        /// <summary>About six seconds. A connection that is only sometimes slow does not show in less.</summary>
        private const int Remembered = 60;
        private const int Fewest = 5;

        private readonly int[] _last = new int[Remembered];
        private readonly int[] _sorted = new int[Remembered];
        private int _count;
        private int _next;

        /// <summary>Four of five packets are at least this fast.</summary>
        private const int SlowPercent = 80;

        /// <summary>The middle one. 0 until it is known, and at least 1 from then on.</summary>
        public int Ticks { get; private set; }

        /// <summary>One that is slow, but not rare. On an uneven connection it is much more than the middle one.</summary>
        public int SlowTicks { get; private set; }

        public void Add(long ticks)
        {
            // Not possible between two devices that were both awake.
            if (ticks < 0 || ticks > int.MaxValue) return;

            _last[_next] = (int)ticks;
            _next = (_next + 1) % Remembered;
            _count = Math.Min(_count + 1, Remembered);
            if (_count < Fewest) return;

            Array.Copy(_last, _sorted, _count);
            Array.Sort(_sorted, 0, _count);
            Ticks = Math.Max(1, _sorted[_count / 2]);
            SlowTicks = Math.Max(1, _sorted[_count * SlowPercent / 100]);
        }
    }
}
