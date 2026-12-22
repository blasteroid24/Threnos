using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A figure that can be put into a pose. Combat never sees it, so bodies can be swapped freely.</summary>
    internal abstract class FighterBody : MonoBehaviour
    {
        public abstract void Apply(in PlaceholderPose pose);

        /// <summary>Shows a captured move over the pose. A body that cannot play clips shows only the pose.</summary>
        public virtual void Apply(in PlaceholderPose pose, in CapturedFrame captured) => Apply(pose);

        /// <summary>Where a striking limb is now, in the world.</summary>
        public abstract Vector3 PointOf(StrikeLimb limb);
    }
}
