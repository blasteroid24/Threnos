using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A figure that can be put into a pose. Combat never sees it, so bodies can be swapped freely.</summary>
    internal abstract class FighterBody : MonoBehaviour
    {
        protected const int PoseEaseTicks = 8;
        private const float MiddleHeight = 0.9f;

        /// <summary>The middle of the body, in the world. The shadow lies under it.</summary>
        public virtual Vector3 Middle => transform.TransformPoint(Vector3.up * MiddleHeight);

        /// <summary>Where a mark sits on the body, in the world.</summary>
        public virtual Vector3 MarkPlace(int index) =>
            transform.TransformPoint(Vector3.up * MarkPoints.HeightOf(index));

        /// <summary>Call once, before showing any clip. A body that cannot play clips has nothing to prepare.</summary>
        public virtual void Prepare(IEnumerable<AnimationClip> clips)
        {
        }

        /// <summary>Lets go of how the body looked, so whatever comes next shows at once instead of easing in.</summary>
        public virtual void Forget()
        {
        }

        /// <param name="easeTicks">How long a body that was showing a clip takes to reach the pose.</param>
        public abstract void Apply(in PlaceholderPose pose, int easeTicks = PoseEaseTicks);

        /// <summary>Shows a clip instead of the pose. A body that cannot play clips shows the pose.</summary>
        /// <param name="surface">Meters from the fighter to the target. Fists and feet stop there.</param>
        public virtual void Apply(in PlaceholderPose pose, in ClipMoment moment, float surface) => Apply(pose);

        /// <summary>Shows a captured move over the pose. A body that cannot play clips shows only the pose.</summary>
        public virtual void Apply(in PlaceholderPose pose, in CapturedFrame captured) => Apply(pose);

        /// <summary>Where a striking limb is now, in the world.</summary>
        public abstract Vector3 PointOf(StrikeLimb limb);
    }
}
