using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A place on the floor and the way somebody looks from there. Animation is drawn like this: ahead, to the left, and up.</summary>
    internal readonly struct FloorFrame
    {
        public FloorFrame(Vector3 origin, Vector3 ahead)
        {
            Origin = origin;
            ahead.y = 0f;
            Ahead = ahead.normalized;
            Left = Vector3.Cross(Ahead, Vector3.up);
        }

        public Vector3 Origin { get; }
        public Vector3 Ahead { get; }
        public Vector3 Left { get; }

        /// <summary>Where a fighter stands, looking the way of the current move.</summary>
        public static FloorFrame Of(FighterState side) => new(GroundSpace.ToWorld(side.Position), GroundSpace.ToWorld(side.Aim));

        /// <summary>In meters.</summary>
        public Vector3 At(float ahead, float left, float up) => Origin + Ahead * ahead + Left * left + Vector3.up * up;
    }
}
