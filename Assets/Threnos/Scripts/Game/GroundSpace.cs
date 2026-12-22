using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Converts combat's whole millimeters to Unity's meters.</summary>
    internal static class GroundSpace
    {
        public const float MetersPerUnit = 0.001f;

        public static Vector3 ToWorld(GroundPosition position) =>
            new Vector3(position.X * MetersPerUnit, 0f, position.Z * MetersPerUnit);
    }
}
