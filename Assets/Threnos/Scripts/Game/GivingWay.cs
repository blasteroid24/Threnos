using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Slides something stiff out of a body and out of the floor. It never turns, and nothing is remembered.</summary>
    internal static class GivingWay
    {
        private const int Passes = 40;

        /// <summary>Two parts of the body can push at once. With half steps they agree instead of throwing it back and forth.</summary>
        private const float StepShare = 0.5f;
        private const float CloseEnough = 0.0002f;

        /// <param name="points">The outline of the thing, in the world.</param>
        /// <param name="start">Where to begin: how far the thing is already moved.</param>
        /// <param name="floor">The lowest height a point may have.</param>
        /// <returns>How far the thing has to be moved from its points.</returns>
        public static Vector3 WayOut(Vector3[] points, Vector3 start, BodyCapsule[] body, float floor)
        {
            var moved = start;
            for (var pass = 0; pass < Passes; pass++)
            {
                var push = Vector3.zero;
                foreach (var part in body) push += PushOutOf(part, points, moved);

                var lowest = float.MaxValue;
                foreach (var point in points) lowest = Mathf.Min(lowest, point.y + moved.y);
                push.y += Mathf.Max(0f, floor - lowest);

                if (push.sqrMagnitude < CloseEnough * CloseEnough) break;
                moved += push * StepShare;
            }

            return moved;
        }

        /// <summary>The way out for the point that is deepest inside.</summary>
        private static Vector3 PushOutOf(in BodyCapsule part, Vector3[] points, Vector3 moved)
        {
            var nearest = part.Radius * part.Radius;
            var away = Vector3.zero;
            foreach (var point in points)
            {
                var place = point + moved;
                var way = place - part.Nearest(place);
                if (way.sqrMagnitude >= nearest) continue;

                nearest = way.sqrMagnitude;
                away = way;
            }

            var distance = away.magnitude;
            return distance < Mathf.Epsilon ? Vector3.zero : away * ((part.Radius - distance) / distance);
        }
    }
}
