using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Where the joint and the end of an arm or leg go when it reaches for a point.</summary>
    internal readonly struct TwoBoneBend
    {
        private const float TightestFold = 0.05f;
        private const float AlmostStraight = 0.001f;

        private TwoBoneBend(Vector3 joint, Vector3 end, Vector3 across)
        {
            Joint = joint;
            End = end;
            Across = across;
        }

        /// <summary>The elbow or knee.</summary>
        public Vector3 Joint { get; }

        /// <summary>The target, or as close to it as the limb can get.</summary>
        public Vector3 End { get; }

        /// <summary>The axis the joint bends around.</summary>
        public Vector3 Across { get; }

        public static TwoBoneBend Solve(
            Vector3 start, Vector3 target, float upperLength, float lowerLength, Vector3 bendToward)
        {
            var line = target - start;
            var shortest = Mathf.Abs(upperLength - lowerLength) + TightestFold;
            var length = Mathf.Clamp(line.magnitude, shortest, upperLength + lowerLength - AlmostStraight);
            var direction = line.normalized;
            var side = Vector3.ProjectOnPlane(bendToward, direction).normalized;

            // Law of cosines: how far along the line the joint sits, and how far out to the side.
            var along = (length * length + upperLength * upperLength - lowerLength * lowerLength) / (2f * length);
            var outward = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            return new TwoBoneBend(
                start + direction * along + side * outward, start + direction * length, Vector3.Cross(direction, side));
        }
    }
}
