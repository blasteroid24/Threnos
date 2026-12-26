using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The timing of a throw with two bodies. Combat has the target on the floor from the grip on; what is seen is a lift that ends
    /// on the tick on which every fall meets the floor. Both bodies ask here, so they always show the same moment.
    /// </summary>
    internal static class GrabThrow
    {
        /// <summary>Ticks from the grip until the thrown body meets the floor, whatever the clip took for it.</summary>
        public const int LandTick = FallPath.LandTick;

        /// <summary>Whether this side is on its way to the floor, or lies there, because somebody took hold of it.</summary>
        public static bool Holds(FighterState side) =>
            side.Action == FighterAction.Down && side.HitBy?.Effect == MoveEffect.Grab;

        /// <summary>For effects and sounds: true on the one tick on which a thrown body meets the floor, also in slow motion.
        /// Where that is says <see cref="FighterView.FloorPoint"/> of the thrown one.</summary>
        public static bool LandsNow(Fight fight, FighterState side) =>
            fight.HasNewFrames && Holds(side) && side.JustReached(LandTick);

        /// <summary>The moment in the clip of the one who is thrown, which starts with the grip.</summary>
        /// <param name="ticks">Since the grip.</param>
        /// <param name="land">Seconds from the grip to the floor in the clip.</param>
        public static float TargetSeconds(float ticks, float land) => ticks < LandTick
            ? land * ticks / LandTick
            : land + (ticks - LandTick) / CombatClock.TicksPerSecond;

        /// <summary>The moment in the clip of the one who throws.</summary>
        /// <param name="ticks">Since the grip.</param>
        /// <param name="ticksToEnd">From the grip to the end of the move. A late grip leaves fewer.</param>
        /// <param name="grip">Seconds into the clip.</param>
        /// <param name="land">Seconds from the grip to the floor in the clip.</param>
        /// <param name="length">Of the clip.</param>
        public static float ThrowerSeconds(float ticks, int ticksToEnd, float grip, float land, float length) => ticks < LandTick
            ? grip + land * ticks / LandTick
            : Mathf.Lerp(grip + land, length, (ticks - LandTick) / (ticksToEnd - LandTick));
    }
}
