using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// How both come to their places before the first round, counted in the ticks that are left until it is announced. Only a picture:
    /// in combat they stand in their places all the time.
    /// </summary>
    internal static class EntrancePath
    {
        /// <summary>So long before the end they have arrived, and take their stance.</summary>
        public const int StanceTicks = 44;

        /// <summary>The last step becomes slower for this long.</summary>
        private const int SlowTicks = 26;

        /// <summary>The camera waits until the two frames are open, and arrives a moment after the fighters.</summary>
        private const int CameraWaits = 24;
        private const int CameraRests = 22;

        /// <summary>Meters to the place where the fight starts.</summary>
        /// <param name="speed">Meters a second, before the last step.</param>
        public static float MetersLeft(int ticksLeft, float speed)
        {
            var ticks = Mathf.Max(0, ticksLeft - StanceTicks);
            var even = ticks < SlowTicks ? ticks * ticks / (2f * SlowTicks) : ticks - SlowTicks * 0.5f;
            return even * speed / CombatClock.TicksPerSecond;
        }

        /// <summary>1 while the camera is as far away as it goes, 0 when it is where the fight wants it.</summary>
        public static float WideShare(int ticksLeft)
        {
            var share = Mathf.Clamp01((ticksLeft - CameraRests) / (float)(Match.EntranceTicks - CameraWaits - CameraRests));
            return share * share * share * (share * (share * 6f - 15f) + 10f);
        }
    }
}
