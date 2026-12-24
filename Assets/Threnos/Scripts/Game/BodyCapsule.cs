using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A part of the body that hanging things may not enter: a line with a thickness, in the world.</summary>
    internal readonly struct BodyCapsule
    {
        public readonly Vector3 From;
        public readonly Vector3 To;
        public readonly float Radius;

        /// <summary>Whether the strips lie around it. They then stay on their own side, even when it moves very fast.</summary>
        public readonly bool IsWrapped;

        public BodyCapsule(Vector3 from, Vector3 to, float radius, bool isWrapped = false)
        {
            From = from;
            To = to;
            Radius = radius;
            IsWrapped = isWrapped;
        }

        public Vector3 Nearest(Vector3 point)
        {
            var along = To - From;
            return From + along * Mathf.Clamp01(Vector3.Dot(point - From, along) / along.sqrMagnitude);
        }
    }
}
