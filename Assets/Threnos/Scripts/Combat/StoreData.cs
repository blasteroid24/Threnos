using System;

namespace Threnos.Combat
{
    /// <summary>For a fighter who keeps a guarded strike and gives it back. They hold one at a time, and a stronger one takes the
    /// place of a weaker one.</summary>
    public sealed class StoreData
    {
        public StoreData(int most, int ticks)
        {
            if (most < 1) throw new ArgumentOutOfRangeException(nameof(most), most, "Must be 1 or more.");
            if (ticks < 1) throw new ArgumentOutOfRangeException(nameof(ticks), ticks, "Must be 1 or more.");

            Most = most;
            Ticks = ticks;
        }

        /// <summary>The most damage that can be kept.</summary>
        public int Most { get; }

        /// <summary>How long it lasts after the last strike that was guarded or caught.</summary>
        public int Ticks { get; }
    }
}
