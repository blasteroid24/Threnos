using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Where a fighter is shown during a finisher: a dash around the target before each strike, always the
    /// same way round. Slow strikes are like the tolls of a bell, and that fighter only steps up to the target.
    /// Combat does not know about it.</summary>
    internal static class FinisherPath
    {
        /// <summary>A dash begins this many ticks before its strike lands.</summary>
        public const int DashLeadTicks = 12;

        public const int DashTicks = 7;

        private const float StrikeRadius = 0.8f;
        private const int ReturnTicks = 12;
        private const float FullTurns = 720f;

        /// <summary>With more ticks than this between its strikes a fighter does not dash.</summary>
        private const int LongestDashGap = 17;

        /// <summary>Ticks after the burst until the winner steps back.</summary>
        public const int UsualStepBack = 14;
        private const int StepBackTicks = 34;

        /// <summary>Whether the fighter does not run around the target.</summary>
        public static bool StaysInFront(FinisherData finisher) => finisher.StrikeGap > LongestDashGap;

        /// <param name="frame">In slow motion it can lie between two.</param>
        /// <param name="startRadius">Meters from the target where the finisher began, and where it ends.</param>
        /// <param name="standOff">Meters from the target for someone who strikes from farther away. 0 is up close.</param>
        /// <param name="stepBackAfter">Ticks from the burst until someone who stayed in front steps back.</param>
        /// <returns>Degrees around the target from where combat has the fighter, and meters from it.</returns>
        public static (float Angle, float Radius) At(
            FinisherData finisher, float frame, float startRadius, float standOff = 0f,
            int stepBackAfter = UsualStepBack)
        {
            if (StaysInFront(finisher)) return (0f, SteppedUp(finisher, frame, startRadius, standOff, stepBackAfter));

            var toFirst = frame - (finisher.FirstStrike - DashLeadTicks);
            if (toFirst <= 0) return (0f, startRadius);

            var strike = Mathf.Min((int)toFirst / finisher.StrikeGap, finisher.Strikes - 1);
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
            StaysInFront(finisher) ? -1 : finisher.StrikeAt(frame + DashLeadTicks);

        /// <summary>How far into a dash this frame is, from 0 to 1. Exactly 0 outside a dash.</summary>
        public static float DashProgress(FinisherData finisher, int frame)
        {
            var toFirst = frame - (finisher.FirstStrike - DashLeadTicks);
            if (toFirst <= 0 || frame > finisher.LastStrike || StaysInFront(finisher)) return 0f;

            var ticks = toFirst % finisher.StrikeGap;
            return ticks <= DashTicks ? ticks / (float)DashTicks : 0f;
        }

        private static float SteppedUp(
            FinisherData finisher, float frame, float startRadius, float standOff, int stepBackAfter)
        {
            var near = Mathf.SmoothStep(0f, 1f, frame / (float)finisher.FirstStrike);
            var back = Mathf.SmoothStep(0f, 1f, (frame - finisher.BurstFrame - stepBackAfter) / (float)StepBackTicks);
            var radius = standOff > 0f ? standOff : Mathf.Min(startRadius, StrikeRadius);
            return Mathf.Lerp(startRadius, radius, near * (1f - back));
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
