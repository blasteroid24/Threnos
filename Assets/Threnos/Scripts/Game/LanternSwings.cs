using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Where Tamsin's lantern is during Every Lamp Home: four swings through the target, each from another side, and then around
    /// them until the chain holds. It is counted in strikes, so other numbers in the data only make it faster or slower.
    /// </summary>
    internal static class LanternSwings
    {
        /// <summary>How often the chain goes around the target in the end.</summary>
        public const float Turns = 2f;

        /// <summary>Of the time between two strikes: a swing leaves its flame this long after it went through.</summary>
        public const float LeavesFlameAfter = 0.17f;

        private const float WindsFrom = 3.35f;
        private const float WindsUntil = 4.3f;

        /// <summary>Strike (0 is the first), then meters from the target: right of her, up from the floor, and away from her.</summary>
        private static readonly Vector4[] Way =
        {
            new Vector4(-1.00f, 0.00f, 1.15f, -0.20f),
            new Vector4(-0.70f, 0.45f, 1.45f, -0.85f),
            new Vector4(-0.35f, 0.95f, 1.40f, -0.80f),
            // From the right, straight through.
            new Vector4(0.00f, 0.10f, 1.30f, -0.22f),
            new Vector4(0.17f, -0.50f, 1.60f, 0.50f),
            new Vector4(0.30f, -0.70f, 1.85f, 0.35f),
            // Around her own back while she spins.
            new Vector4(0.50f, -0.90f, 1.70f, -0.80f),
            new Vector4(0.68f, -0.40f, 1.40f, -2.10f),
            new Vector4(0.84f, 0.70f, 1.15f, -1.45f),
            new Vector4(1.00f, 0.10f, 1.00f, -0.22f),
            new Vector4(1.17f, -0.40f, 0.85f, 0.50f),
            new Vector4(1.34f, -0.60f, 1.25f, 0.15f),
            // Over her head and down.
            new Vector4(1.60f, -0.20f, 1.95f, -1.10f),
            new Vector4(1.80f, 0.10f, 2.08f, -1.30f),
            new Vector4(2.00f, 0.05f, 1.65f, -0.22f),
            new Vector4(2.17f, 0.00f, 0.75f, -0.55f),
            // Low past her side and up.
            new Vector4(2.40f, 0.30f, 0.45f, -1.30f),
            new Vector4(2.68f, 0.30f, 0.40f, -1.90f),
            new Vector4(2.86f, 0.15f, 0.55f, -1.05f),
            new Vector4(3.00f, 0.05f, 1.15f, -0.22f),
            new Vector4(3.17f, 0.10f, 1.80f, -0.45f),
            // Around the target, twice.
            new Vector4(3.35f, 0.42f, 1.50f, 0.00f),
            new Vector4(3.46f, 0.00f, 1.42f, 0.42f),
            new Vector4(3.57f, -0.42f, 1.35f, 0.00f),
            new Vector4(3.68f, 0.00f, 1.28f, -0.42f),
            new Vector4(3.80f, 0.40f, 1.20f, 0.00f),
            new Vector4(3.92f, 0.00f, 1.13f, 0.38f),
            new Vector4(4.05f, -0.35f, 1.07f, 0.00f),
            new Vector4(4.30f, -0.05f, 1.02f, -0.32f),
        };

        /// <summary>Where the flames stand around the target, each at the end of its swing. As above.</summary>
        private static readonly Vector3[] Flames =
        {
            new Vector3(-0.30f, 1.85f, 0.72f),
            new Vector3(0.30f, 0.80f, 0.78f),
            new Vector3(-0.30f, 0.72f, -0.72f),
            new Vector3(0.30f, 1.90f, -0.62f),
        };

        public static int FlameCount => Flames.Length;

        /// <param name="outward">Flat, from the fighter to the target, 1 long.</param>
        public static Vector3 At(FinisherData finisher, float frame, Vector3 target, Vector3 outward)
        {
            var strike = StrikeOn(finisher, frame);
            var next = 1;
            while (next < Way.Length - 1 && Way[next].x < strike) next++;
            var from = Way[next - 1];
            var to = Way[next];
            var gap = to.x - from.x;
            var share = Mathf.Clamp01((strike - from.x) / gap);
            var leaves = SpeedAt(next - 1) * gap;
            var arrives = SpeedAt(next) * gap;
            var share2 = share * share;
            var share3 = share2 * share;
            var place = PlaceOf(from) * (2f * share3 - 3f * share2 + 1f) + leaves * (share3 - 2f * share2 + share) +
                PlaceOf(to) * (3f * share2 - 2f * share3) + arrives * (share3 - share2);
            return Place(place, target, outward);
        }

        public static Vector3 FlameAt(int index, Vector3 target, Vector3 outward) => Place(Flames[index], target, outward);

        /// <summary>The frame on which a strike leaves its flame.</summary>
        public static int FlameFrame(FinisherData finisher, int strike) =>
            finisher.FirstStrike + Mathf.RoundToInt((strike + LeavesFlameAfter) * finisher.StrikeGap);

        /// <summary>The frame on which the chain begins to go around the target.</summary>
        public static int WindFrame(FinisherData finisher) =>
            finisher.FirstStrike + Mathf.RoundToInt(WindsFrom * finisher.StrikeGap);

        /// <summary>How often the chain is around the target now.</summary>
        public static float TurnsOn(FinisherData finisher, float frame) =>
            Turns * Mathf.InverseLerp(WindsFrom, WindsUntil, StrikeOn(finisher, frame));

        private static float StrikeOn(FinisherData finisher, float frame) =>
            (frame - finisher.FirstStrike) / finisher.StrikeGap;

        private static Vector3 PlaceOf(Vector4 key) => new Vector3(key.y, key.z, key.w);

        /// <summary>Along the line from the point before to the one after. It rests at both ends.</summary>
        private static Vector3 SpeedAt(int index)
        {
            if (index == 0 || index == Way.Length - 1) return Vector3.zero;
            return (PlaceOf(Way[index + 1]) - PlaceOf(Way[index - 1])) / (Way[index + 1].x - Way[index - 1].x);
        }

        private static Vector3 Place(Vector3 seen, Vector3 target, Vector3 outward) =>
            target + Vector3.Cross(Vector3.up, outward) * seen.x + Vector3.up * seen.y + outward * seen.z;
    }
}
