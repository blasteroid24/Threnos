using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The way of somebody who is thrown over a shoulder. In combat they are on the other side at once.</summary>
    internal static class ThrowArc
    {
        /// <summary>They land when the clip of the fall does.</summary>
        public const int Ticks = FallPath.LandTick;

        /// <summary>High enough to clear the one who throws.</summary>
        private const float Height = 1.5f;

        /// <param name="frame">Ticks since the throw. 0 is the hit itself.</param>
        public static Vector3 At(Vector3 from, Vector3 to, float frame)
        {
            var way = Mathf.Clamp01(frame / Ticks);
            return Vector3.Lerp(from, to, way) + Vector3.up * (Height * 4f * way * (1f - way));
        }
    }
}
