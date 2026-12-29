using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>How a beaten or thrown fighter goes to the floor and comes up again. Combat only says when.</summary>
    internal static class FallPath
    {
        public const int LandTick = 24;
        public const int RiseTicks = 34;

        /// <summary>A beaten fighter finds the knees or the hip first, unless the blow throws them.</summary>
        public const int KnockoutLandTick = 44;

        /// <summary>In millimeters. Whoever is pushed less than this only falls over.</summary>
        private const int LeastFlight = 1000;
        private const int BounceTicks = 10;
        private const float Bounce = 0.05f;

        /// <summary>The frame of the fall on which the body meets the floor. Whoever comes down out of the air is there at once.</summary>
        public static int LandTickOf(FighterState side) =>
            side.FellFromAir ? 0
            : IsRiddenDown(side) ? side.Opponent.Data.Finisher.SlamTicks
            : side.GetsUp || IsThrownDown(side) || IsBlownAway(side) ? LandTick : KnockoutLandTick;

        /// <summary>Whether the blow that put them there throws people down, also when it was the last one of a round.</summary>
        public static bool IsThrownDown(FighterState side) =>
            side.Action == FighterAction.Down && !side.FellFromAir && side.HitBy != null && side.HitBy.Hit.Knockdown > 0;

        /// <summary>Whether the last blow of a finisher takes them to the floor with the other one on top.</summary>
        public static bool IsRiddenDown(FighterState side) =>
            side.Action == FighterAction.Down && !side.FellFromAir && side.HitBy != null &&
            side.HitBy.Effect == MoveEffect.Finisher && side.Opponent.Data.Finisher.SlamTicks > 0;

        /// <summary>Whether the last blow of a finisher sends them flying. In combat they are at the end of the way after a few ticks.</summary>
        public static bool IsBlownAway(FighterState side) =>
            side.Action == FighterAction.Down && !side.FellFromAir && side.HitBy != null &&
            side.HitBy.Effect == MoveEffect.Finisher && side.HitBy.Hit.PushBack >= LeastFlight;

        /// <summary>True on the one frame on which this side reaches the floor with them. A dummy does not fall, and is still hit.</summary>
        public static bool SlamsNow(FighterState side) =>
            side.Action == FighterAction.Finisher && side.Data.Finisher.SlamTicks > 0 &&
            side.JustReached(side.Data.Finisher.BurstFrame + side.Data.Finisher.SlamTicks);

        /// <summary>True on the one frame on which somebody comes down out of the air.</summary>
        public static bool LandsFromAir(FighterState side) =>
            side.Action == FighterAction.Down && side.FellFromAir && side.JustReached(0);

        /// <summary>Whoever came down out of the air lies there from the start.</summary>
        /// <returns>0 is standing, 1 is flat on the back.</returns>
        public static float LyingAt(FighterState side)
        {
            if (!side.FellFromAir) return LyingAt(side.Frame, side.StunTicks);
            return LyingAt(side.Frame + LandTick, side.StunTicks == 0 ? 0 : side.StunTicks + LandTick);
        }

        /// <returns>0 is standing, 1 is flat on the back.</returns>
        /// <param name="stands">The frame of the last tick on the floor. 0 for a fighter who stays down.</param>
        public static float LyingAt(int frame, int stands)
        {
            if (frame < LandTick)
            {
                // Faster and faster, like anything that tips over.
                var fallen = frame / (float)LandTick;
                return fallen * fallen;
            }

            var bounce = Mathf.Clamp01((frame - LandTick) / (float)BounceTicks);
            var lying = 1f - Bounce * Mathf.Sin(bounce * Mathf.PI);
            // The body is upright again halfway, and then straightens its legs.
            return stands == 0 ? lying : lying * (1f - Mathf.SmoothStep(0f, 1f, RiseAt(frame, stands) * 1.6f));
        }

        /// <returns>0 while the fighter lies there, 1 when they stand again.</returns>
        public static float RiseAt(int frame, int stands) =>
            stands == 0 ? 0f : Mathf.Clamp01((frame - stands + RiseTicks) / (float)RiseTicks);
    }
}
