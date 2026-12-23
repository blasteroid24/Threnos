using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The five places on a target where marks appear, in the order they are filled.</summary>
    internal static class MarkPoints
    {
        /// <summary>Far enough forward that the target's arms never cover a mark.</summary>
        private const float FrontMeters = 0.5f;

        /// <param name="index">0 to <see cref="FighterState.MostMarks"/> - 1.</param>
        public static Vector3 World(FighterState target, int index, Vector3 towardCamera)
        {
            var side = Vector3.Cross(Vector3.up, towardCamera).normalized;
            var (across, height) = index switch
            {
                0 => (0f, 1.3f),
                1 => (-0.05f, 1.02f),
                2 => (0.02f, 1.66f),
                3 => (0.03f, 0.55f),
                _ => (0.07f, 1.48f),
            };
            return GroundSpace.ToWorld(target.Position) + Vector3.up * height + side * across +
                towardCamera * FrontMeters;
        }
    }
}
