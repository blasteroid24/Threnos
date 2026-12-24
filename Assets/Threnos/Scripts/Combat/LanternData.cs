using System;

namespace Threnos.Combat
{
    /// <summary>For a fighter who throws a lantern on a chain and can leave it burning on the floor.</summary>
    public sealed class LanternData
    {
        public LanternData(int ticks)
        {
            if (ticks < 1) throw new ArgumentOutOfRangeException(nameof(ticks), ticks, "Must be 1 or more.");

            Ticks = ticks;
        }

        /// <summary>How long it stays planted before it comes home by itself.</summary>
        public int Ticks { get; }
    }
}
