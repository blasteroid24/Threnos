using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Where a fighter is shown during a finisher: a dash around the target before each strike, always the
    /// same way round. Combat does not know about it.</summary>
    internal static class FinisherPath
    {
        /// <summary>A dash begins this many ticks before its strike lands.</summary>
        public const int DashLeadTicks = 12;

        public const int DashTicks = 7;

        private const float StrikeRadius = 0.8f;
        private const int ReturnTicks = 12;
        private const float FullTurns = 720f;

        /// <param name="startRadius">Meters from the target where the finisher began, and where it ends.</param>
        /// <returns>Degrees around the target from where combat has the fighter, and meters from it.</returns>
        public static (float Angle, float Radius) At(FinisherData finisher, int frame, float startRadius)
        {
            var toFirst = frame - (finisher.FirstStrike - DashLeadTicks);
            if (toFirst <= 0) return (0f, startRadius);

            var strike = Mathf.Min(toFirst / finisher.StrikeGap, finisher.Strikes - 1);
            var dash = Mathf.SmoothStep(0f, 1f, (toFirst - strike * finisher.StrikeGap) / (float)DashTicks);
            var from = strike == 0 ? 0f : AngleOf(strike - 1);
            var angle = Mathf.Lerp(from, AngleOf(strike), dash);
            var radius = strike == 0 ? Mathf.Lerp(startRadius, StrikeRadius, dash) : StrikeRadius;

            var back = Mathf.SmoothStep(
                0f, 1f, (frame - finisher.LastStrike - finisher.StrikeGap) / (float)ReturnTicks);
            return (Mathf.Lerp(angle, FullTurns, back), Mathf.Lerp(radius, startRadius, back));
        }

        /// <summary>The dash that starts on this frame, counted from 0, or -1.</summary>
        public static int DashStartingAt(FinisherData finisher, int frame) =>
            finisher.StrikeAt(frame + DashLeadTicks);

        /// <summary>How far into a dash this frame is, from 0 to 1. Exactly 0 outside a dash.</summary>
        public static float DashProgress(FinisherData finisher, int frame)
        {
            var toFirst = frame - (finisher.FirstStrike - DashLeadTicks);
            if (toFirst <= 0 || frame > finisher.LastStrike) return 0f;

            var ticks = toFirst % finisher.StrikeGap;
            return ticks <= DashTicks ? ticks / (float)DashTicks : 0f;
        }

        // Each stop is further round than the last, so the fighter passes in front, then behind, then in front.
        private static float AngleOf(int strike) => strike switch
        {
            0 => 25f,
            1 => 165f,
            2 => 320f,
            3 => 500f,
            _ => 705f,
        };
    }
}
