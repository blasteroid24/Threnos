using System;

namespace Threnos.Combat
{
    /// <summary>How somebody who was kicked off the floor flies, in whole millimeters and ticks. The same for every fighter.</summary>
    public static class AirRules
    {
        /// <summary>Taken from the speed upward on every tick. Close to the real thing.</summary>
        public const int Gravity = 3;

        /// <summary>What a strike gives somebody who is in the air already, if it does not launch by itself.</summary>
        public const int Lift = 42;

        /// <summary>Each hit in the air lifts this much less than the one before, so they come down in the end.</summary>
        public const int LiftLossPerHit = 6;

        /// <summary>Down to the floor at once. A strike that throws a standing target on the floor does this to a flying one.</summary>
        public const int SlamSpeed = 70;

        /// <summary>From meeting the floor until they stand again.</summary>
        public const int DownTicks = 44;

        /// <param name="airHits">How often they were hit since they left the floor, with the hit that launched them.</param>
        /// <param name="isRepeated">Whether the same move already landed in this combo. Then it lifts nobody, so nobody can be
        /// kept in the air with one strike.</param>
        /// <param name="isLast">Whether it is the last hit of its move. Only that one launches.</param>
        /// <returns>The speed upward after a hit.</returns>
        public static int RiseOf(MoveData move, int airHits, bool isRepeated, bool isLast = true)
        {
            if (isRepeated) return 0;

            var rise = move.Hit.Launch > 0 && isLast ? move.Hit.Launch : Lift;
            return Math.Max(0, rise - LiftLossPerHit * airHits);
        }

        /// <summary>Ticks until somebody at this height meets the floor, if nobody hits them again.</summary>
        public static int TicksToLand(int height, int rise)
        {
            var ticks = 0;
            do
            {
                rise -= Gravity;
                height += rise;
                ticks++;
            }
            while (height > 0);

            return ticks;
        }
    }
}
