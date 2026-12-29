using System;
using Threnos.Combat;

namespace Threnos.Game
{
    /// <summary>Turns rendered time into whole combat ticks.</summary>
    public sealed class TickTimer
    {
        private const double TickSeconds = 1.0 / CombatClock.TicksPerSecond;

        /// <summary>
        /// A frame this close to one tick counts as exactly one. Without it, tiny timing noise at 60 FPS would
        /// sometimes run 0 ticks and then 2, which looks like a stutter.
        /// </summary>
        private const double SnapSeconds = 0.002;

        /// <summary>After a long stall the fight continues slightly late instead of racing to catch up.</summary>
        private const int MostTicksPerFrame = 5;

        private double _waiting;

        /// <summary>How much of the next tick has passed, from 0 to 1.</summary>
        public float Share => (float)Math.Min(1.0, _waiting / TickSeconds);

        /// <param name="seconds">Real time since the last rendered frame.</param>
        /// <param name="slowdown">1 for full speed, 2 for half, 4 for a quarter.</param>
        public int Advance(double seconds, int slowdown)
        {
            if (slowdown < 1) throw new ArgumentOutOfRangeException(nameof(slowdown), slowdown, "Must be 1 or more.");
            if (Math.Abs(seconds - TickSeconds) < SnapSeconds) seconds = TickSeconds;

            _waiting += seconds / slowdown;

            // Half a millionth of a tick absorbs rounding, so four quarter ticks always make one.
            var ticks = (int)(_waiting / TickSeconds + 5e-7);
            _waiting = Math.Max(0, _waiting - ticks * TickSeconds);
            if (ticks <= MostTicksPerFrame) return ticks;

            _waiting = 0;
            return MostTicksPerFrame;
        }

        public void Clear() => _waiting = 0;
    }
}
