using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A figure that can be put into a pose. Combat never sees it, so bodies can be swapped freely.</summary>
    internal abstract class FighterBody : MonoBehaviour
    {
        /// <summary>Call once, before showing any clip. A body that cannot play clips has nothing to prepare.</summary>
        public virtual void Prepare(IEnumerable<AnimationClip> clips)
        {
        }

        public abstract void Apply(in PlaceholderPose pose);

        /// <summary>Shows a clip instead of the pose. A body that cannot play clips shows the pose.</summary>
        /// <param name="surface">Meters from the fighter to the target. Fists and feet stop there.</param>
        public virtual void Apply(in PlaceholderPose pose, in ClipMoment moment, float surface) => Apply(pose);

        /// <summary>Shows a captured move over the pose. A body that cannot play clips shows only the pose.</summary>
        public virtual void Apply(in PlaceholderPose pose, in CapturedFrame captured) => Apply(pose);

        /// <summary>Where a striking limb is now, in the world.</summary>
        public abstract Vector3 PointOf(StrikeLimb limb);
    }
}
