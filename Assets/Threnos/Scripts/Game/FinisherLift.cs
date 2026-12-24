using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// How high somebody hangs who is lifted by the blows of a finisher, and how they come down with the last one. Combat knows
    /// nothing of it. In meters.
    /// </summary>
    internal static class FinisherLift
    {
        /// <summary>Each blow takes this long to lift them.</summary>
        private const float RiseTicks = 13f;

        /// <summary>From the height of a person to the floor, a little faster than a fall.</summary>
        private const float DropTicks = 22f;

        private const float HoverTicks = 90f;
        private const float Hover = 0.025f;

        /// <param name="frame">Ticks since the finisher connected.</param>
        /// <param name="lift">How high the last blow gets them.</param>
        public static float At(FinisherData finisher, float frame, float lift)
        {
            var share = 0f;
            for (var strike = 0; strike < finisher.Strikes; strike++)
            {
                var since = frame - finisher.FirstStrike - strike * finisher.StrikeGap;
                share += EaseOut(since / RiseTicks) / finisher.Strikes;
            }

            return lift * share * (1f + Hover * Mathf.Sin(frame / HoverTicks * 2f * Mathf.PI));
        }

        /// <param name="frame">Ticks since they were let go.</param>
        /// <param name="lands">The tick on which the body meets the floor. With time to spare they hang there first.</param>
        public static float Falling(float from, float frame, int lands)
        {
            var fallen = Mathf.Clamp01((frame - Mathf.Max(0f, lands - DropTicks)) / Mathf.Min(lands, DropTicks));
            return from * (1f - fallen * fallen);
        }

        private static float EaseOut(float progress)
        {
            var left = 1f - Mathf.Clamp01(progress);
            return 1f - left * left;
        }
    }
}
