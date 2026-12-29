using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Turns as arrows: along the axis, as long as the angle in radians. Unlike quaternions they can be added and shortened.</summary>
    internal static class Turning
    {
        private const float Nothing = 1e-6f;

        /// <summary>The short way from one turn to another, seen from the parent.</summary>
        public static Vector3 Between(Quaternion from, Quaternion to)
        {
            var turn = to * Quaternion.Inverse(from);
            var axis = new Vector3(turn.x, turn.y, turn.z);
            var side = axis.magnitude;
            if (side < Nothing) return Vector3.zero;
            return axis * (2f * Mathf.Atan2(turn.w < 0f ? -side : side, Mathf.Abs(turn.w)) / side);
        }

        public static Quaternion By(Vector3 arrow)
        {
            var angle = arrow.magnitude;
            return angle < Nothing ? Quaternion.identity : Quaternion.AngleAxis(angle * Mathf.Rad2Deg, arrow / angle);
        }
    }
}
