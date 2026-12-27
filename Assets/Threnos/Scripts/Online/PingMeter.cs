using System;

namespace Threnos.Online
{
    /// <summary>
    /// How long something needs to the other device and back. Single packets are late, and a device that was away for a moment says
    /// nonsense, so it is the middle one of the last few.
    /// </summary>
    internal sealed class PingMeter
    {
        private const int Remembered = 15;
        private const int Fewest = 5;

        private readonly int[] _last = new int[Remembered];
        private readonly int[] _sorted = new int[Remembered];
        private int _count;
        private int _next;

        /// <summary>0 until it is known, and at least 1 from then on.</summary>
        public int Ticks { get; private set; }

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
        }
    }
}
