using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The stones of The Last Arch around the opponent. The first two blows push up a pillar on each side. The next two send three
    /// wedges each up beside a pillar, which lock into a half circle on top of it. The keystone closes the arch with the burst.
    /// Every joint points at the middle of the circle, so the stones meet face to face. Places are in meters from the opponent:
    /// x away from Bako, y up.
    /// </summary>
    internal static class ArchPath
    {
        public const int Sides = 2;

        /// <summary>On top of each pillar.</summary>
        public const int Wedges = 3;

        /// <summary>Meters from the opponent that Bako needs, so no stone comes up through him.</summary>
        public const float StandOff = 1.62f;

        /// <summary>From the middle of the circle to the middle of its stones.</summary>
        internal const float Radius = 0.98f;
        internal const float Thickness = 0.4f;
        internal const float PillarHeight = 1f;

        /// <summary>From the front of the arch to its back.</summary>
        internal const float Depth = 0.56f;

        /// <summary>How much of the circle one wedge and half of the keystone take, in degrees.</summary>
        internal const float WedgeAngle = 25f;
        internal const float HalfKeystoneAngle = 90f - Wedges * WedgeAngle;

        /// <summary>The keystone stands out a little above the others, as in a real arch.</summary>
        internal const float KeystoneRadius = 1.05f;

        /// <summary>A pillar is on its way this long before its blow lands.</summary>
        internal const int RiseTicks = 6;

        /// <summary>A wedge needs this long. The next one follows a little later, and the last one arrives with the blow.</summary>
        private const int ClimbTicks = 9;
        private const int NextWedgeTicks = 2;

        /// <summary>A blow swings the stones in, and this long after it they stand where they belong.</summary>
        private const float SettleTicks = 12f;
        private const float SwingInTicks = 3f;
        private const float PillarSwing = 8f;
        private const float WedgeSwing = 11f;

        /// <summary>Middle of a pillar that is still in the floor.</summary>
        private const float Hidden = -0.6f;

        /// <summary>A wedge starts as far below the floor, and climbs this far beside the pillar.</summary>
        private const float ClimbFrom = -0.45f;
        private const float ClimbAside = 0.62f;
        private const float LocksFrom = 0.55f;

        /// <summary>The keystone falls for this long.</summary>
        internal const int DropTicks = 15;
        private const float DropFrom = 4.9f;

        /// <summary>The side a blow comes from: 1 is away from Bako. They take turns.</summary>
        public static int SideOf(int strike) => strike % Sides == 0 ? 1 : -1;

        /// <summary>How many stones a blow brings.</summary>
        public static int StonesOf(int strike) => strike < Sides ? 1 : Wedges;

        /// <summary>The frame on which the first stone of a blow starts to rise.</summary>
        public static int RisesOn(FinisherData finisher, int strike) => LandsOn(finisher, strike, 0) - WayOf(strike);

        /// <summary>Whether this stone of the blow stands in the picture.</summary>
        public static bool IsThere(FinisherData finisher, int strike, int stone, float frame) =>
            frame >= LandsOn(finisher, strike, stone) - WayOf(strike) && frame < FallsOn(finisher, strike);

        /// <summary>The arch comes down after the keystone: the half circle at once, then the far pillar, before the body falls
        /// against it, and last the one beside Bako.</summary>
        public static int FallsOn(FinisherData finisher, int strike) =>
            finisher.BurstFrame + (strike < Sides ? 7 + strike * 8 : 3 + (strike - Sides) * 3);

        /// <returns>Where the middle of the stone is, how far beside the arch, and which way its outer side faces: 0 degrees is away
        /// from the middle, 90 is up.</returns>
        public static (float Out, float Height, float Aside, float Angle) StoneAt(FinisherData finisher, int strike, int stone, float frame)
        {
            var since = frame - StrikeFrame(finisher, strike);
            var way = Mathf.Clamp01((frame - LandsOn(finisher, strike, stone) + WayOf(strike)) / WayOf(strike));
            way = 1f - (1f - way) * (1f - way);
            // Farthest in when it lands.
            var swing = since < 0f
                ? Mathf.Clamp01(1f + since / SwingInTicks)
                : 1f - Mathf.SmoothStep(0f, 1f, since / SettleTicks);
            if (strike < Sides)
                return Swung(Radius, Mathf.Lerp(Hidden, PillarHeight / 2f, way), 0f, 90f, PillarSwing * swing, 0f);

            // Along the pillar, then around the circle.
            var goal = (stone + 0.5f) * WedgeAngle;
            var along = Mathf.Lerp(ClimbFrom, PillarHeight + goal * Mathf.Deg2Rad * Radius, way);
            var angle = Mathf.Max(0f, along - PillarHeight) / Radius;
            return Swung(
                Mathf.Cos(angle) * Radius, Mathf.Min(along, PillarHeight) + Mathf.Sin(angle) * Radius,
                ClimbAside * (1f - Mathf.SmoothStep(0f, 1f, (way - LocksFrom) / (1f - LocksFrom))), angle * Mathf.Rad2Deg,
                WedgeSwing * swing, PillarHeight);
        }

        /// <summary>The same in the world.</summary>
        /// <param name="center">Where the opponent stood when it was built.</param>
        /// <param name="away">From Bako to there.</param>
        public static Pose PoseAt(FinisherData finisher, int strike, int stone, float frame, Vector3 center, Vector3 away)
        {
            var (outward, height, aside, angle) = StoneAt(finisher, strike, stone, frame);
            var way = away * SideOf(strike);
            // On the same side for both halves.
            var beside = Vector3.Cross(Vector3.up, away);
            var outer = way * Mathf.Cos(angle * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(angle * Mathf.Deg2Rad);
            return new Pose(
                center + way * outward + Vector3.up * height + beside * aside,
                Quaternion.LookRotation(Vector3.Cross(way, Vector3.up), outer));
        }

        public static bool IsKeystoneThere(FinisherData finisher, float frame) =>
            frame >= finisher.BurstFrame - DropTicks && frame < FallsOn(finisher, Sides);

        /// <summary>How high the middle of the keystone is. It closes the arch exactly on the burst.</summary>
        public static float KeystoneHeight(FinisherData finisher, float frame)
        {
            var fallen = Mathf.Clamp01((frame - finisher.BurstFrame + DropTicks) / DropTicks);
            return Mathf.Lerp(DropFrom, PillarHeight + KeystoneRadius, fallen * fallen);
        }

        private static int StrikeFrame(FinisherData finisher, int strike) => finisher.FirstStrike + strike * finisher.StrikeGap;

        private static int LandsOn(FinisherData finisher, int strike, int stone) =>
            StrikeFrame(finisher, strike) - (StonesOf(strike) - 1 - stone) * NextWedgeTicks;

        private static int WayOf(int strike) => strike < Sides ? RiseTicks : ClimbTicks;

        /// <summary>Turns a stone in around the inner edge it stands on.</summary>
        private static (float, float, float, float) Swung(
            float outward, float height, float aside, float angle, float swing, float edgeHeight)
        {
            const float edge = Radius - Thickness / 2f;
            var (sine, cosine) = (Mathf.Sin(swing * Mathf.Deg2Rad), Mathf.Cos(swing * Mathf.Deg2Rad));
            var (x, y) = (outward - edge, height - edgeHeight);
            return (edge + x * cosine - y * sine, edgeHeight + x * sine + y * cosine, aside, angle + swing);
        }
    }
}
