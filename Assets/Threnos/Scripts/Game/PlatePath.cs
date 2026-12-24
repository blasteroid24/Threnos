using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The way of iron plates that leave a body, stand in a ring around something, and come back.</summary>
    internal static class PlatePath
    {
        /// <summary>One plate leaves after the other.</summary>
        private const float LagPerPlate = 0.6f;

        /// <summary>Toward the one who sent them the ring is flatter, or it would go through that body.</summary>
        private const float Flatness = 0.68f;

        /// <param name="frame">Ticks since the move began.</param>
        /// <param name="leaves">When the first plate goes.</param>
        /// <param name="arrives">When the last plate is there.</param>
        /// <param name="turns">When they start for home.</param>
        /// <param name="home">When all of them are home.</param>
        /// <returns>0 is at home, 1 is in the ring.</returns>
        public static float ShareAt(float frame, int plate, int plates, float leaves, float arrives, float turns, float home)
        {
            var lag = LagPerPlate * plate;
            var last = LagPerPlate * (plates - 1);
            if (frame >= turns)
                return 1f - Mathf.SmoothStep(0f, 1f, (frame - turns - lag) / (home - turns - last));

            // Off with a jerk, and slower where they arrive.
            var left = 1f - Mathf.Clamp01((frame - leaves - lag) / (arrives - leaves - last));
            return 1f - left * left;
        }

        /// <summary>The way out from the middle of the ring to one plate. Flat, and one meter long at most.</summary>
        /// <param name="turned">Degrees the ring has turned.</param>
        /// <param name="toOwner">From the middle to the one who sent them.</param>
        public static Vector3 Outward(int plate, int plates, float turned, Vector3 toOwner)
        {
            var angle = (turned + 360f * plate / plates) * Mathf.Deg2Rad;
            toOwner.y = 0f;
            toOwner = toOwner.normalized;
            return Vector3.Cross(Vector3.up, toOwner) * Mathf.Cos(angle) + toOwner * (Mathf.Sin(angle) * Flatness);
        }

        /// <summary>Every second plate is up, the others are down, so lines between them make a cage.</summary>
        public static float HeightOf(int plate, float spread) => (plate & 1) == 0 ? spread : -spread;
    }
}
