using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Bends a knee just as far as the foot needs. Which way it bends is read off the leg, so the look of a clip stays. A leg that is
    /// almost straight does not say it clearly, or even says it the wrong way around, and then the thigh does.
    /// </summary>
    internal static class KneeBend
    {
        /// <summary>How much the thigh counts against the leg. With a bent knee it is hardly noticed.</summary>
        private const float ThighShare = 0.1f;

        /// <param name="toHip">From the knee.</param>
        /// <param name="toFoot">From the knee.</param>
        /// <param name="hinge">The axis of the thigh around which a foot goes back, away from the shin's straight line.</param>
        /// <param name="degrees">Between both parts of the leg when it is done. 180 is straight.</param>
        /// <returns>What to turn the lower leg by, in the world.</returns>
        public static Quaternion Turn(Vector3 toHip, Vector3 toFoot, Vector3 hinge, float degrees)
        {
            var across = Vector3.Cross(toHip.normalized, toFoot.normalized);
            var now = Vector3.Angle(toHip, toFoot);
            if (Vector3.Dot(across, hinge) < 0f)
            {
                across = -across;
                now = 360f - now;
            }

            return Quaternion.AngleAxis(degrees - now, (across + hinge.normalized * ThighShare).normalized);
        }
    }
}
