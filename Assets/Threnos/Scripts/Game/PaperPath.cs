using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>When Oriel's paper opens, shuts and moves, and where. Combat only knows the ticks on which it strikes.</summary>
    internal static class PaperPath
    {
        /// <summary>A sheet opens in this many ticks.</summary>
        public const int OpenTicks = 6;

        /// <summary>An open sheet becomes a ball in this many ticks.</summary>
        public const int CrumpleTicks = 9;

        /// <summary>Paper moves in steps of this many ticks: longer when it stands, short when it strikes.</summary>
        public const int StandingStep = 8;
        public const int WarningStep = 3;
        public const int StrikingStep = 2;

        /// <summary>In the finisher she is folded flat and gone from here until the last figure opens.</summary>
        public const int GoneFrame = 17;
        public const int OutBeforeBurst = 8;

        /// <summary>A copy unfolds so many ticks before its strike, and crumples so many after it.</summary>
        public const int CopyLead = 13;
        public const int CopyStays = 6;

        /// <summary>The crumpled sheets lift off the floor so many ticks before the burst, and are one figure so many before it.</summary>
        public const int LiftBeforeBurst = 56;
        public const int GatherBeforeBurst = 24;

        private const int ShutTicks = 8;
        private const int SwapTicks = 5;
        private const float FloorBall = 0.15f;
        private const float GatherHeight = 1f;

        private static readonly float[] Sides = { 28f, 197f, -34f, 158f, 6f };

        /// <summary>The moment a strike of paper shows: always one of its few steps, and exactly the hit on the hit.</summary>
        public static int StrikeStep(int frame, int hitFrame)
        {
            var since = frame - hitFrame;
            var step = Mathf.FloorToInt(since / (float)StrikingStep) * StrikingStep;
            return Mathf.Max(0, hitFrame + step);
        }

        /// <summary>How open both sheets are while they trade places: shut to a line on the tick it happens.</summary>
        public static float OpenInSwap(float frame, int swapFrame) => frame < swapFrame
            ? Mathf.SmoothStep(0f, 1f, (swapFrame - frame) / SwapTicks)
            : Mathf.SmoothStep(0f, 1f, (frame - swapFrame + 1f) / SwapTicks);

        /// <summary>How open she herself is in the finisher.</summary>
        public static float OpenInFinisher(FinisherData finisher, float frame)
        {
            if (frame < GoneFrame) return Mathf.SmoothStep(0f, 1f, (GoneFrame - frame) / ShutTicks);
            return Mathf.SmoothStep(0f, 1f, (frame - finisher.BurstFrame + OutBeforeBurst) / OutBeforeBurst);
        }

        public static bool IsGone(FinisherData finisher, float frame) =>
            frame >= GoneFrame && frame <= finisher.BurstFrame - OutBeforeBurst;

        /// <summary>Where a copy strikes from, in degrees around the target. 0 is where the finisher began.</summary>
        public static float SideOf(int strike) => Sides[strike % Sides.Length];

        /// <summary>From the floor up in one swing around the target into the last figure.</summary>
        /// <param name="from">Where the crumpled sheet lay.</param>
        /// <param name="to">The place of the last figure, on the floor.</param>
        /// <param name="sheet">Which of them. The later ones follow a little behind.</param>
        public static Vector3 Gathering(Vector3 from, Vector3 to, int sheet, int sheets, float ticksToBurst)
        {
            var late = 0.3f * sheet / sheets;
            var share = Mathf.InverseLerp(LiftBeforeBurst, GatherBeforeBurst, ticksToBurst);
            var lifted = Mathf.SmoothStep(0f, 1f, share / 0.45f - late);
            var gathered = Mathf.SmoothStep(0f, 1f, (share - 0.32f - late * 0.5f) / (0.68f - late * 0.5f));
            var place = Vector3.Lerp(from, to, gathered);
            place.y = Mathf.Lerp(from.y, GatherHeight + 0.12f * Mathf.Sin(sheet * 2.1f) * (1f - gathered), lifted);
            return place;
        }

        /// <summary>A ball of paper drops from the middle of a body and rolls to rest.</summary>
        /// <param name="ticks">Since it was let go.</param>
        public static Vector3 Falling(Vector3 from, Vector3 push, float ticks)
        {
            const float gravity = 0.0032f;
            const float slows = 0.9f;
            var height = Mathf.Max(FloorBall, from.y - 0.5f * gravity * ticks * ticks);
            // The air stops it soon: the sum of a speed that shrinks on each tick.
            var way = push * ((1f - Mathf.Pow(slows, ticks)) / (1f - slows));
            return new Vector3(from.x + way.x, height, from.z + way.z);
        }
    }
}
