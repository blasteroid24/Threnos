using UnityEngine;

namespace Threnos.Game
{
    /// <summary>One moment of a captured move, ready to show on a body.</summary>
    internal readonly struct CapturedFrame
    {
        public CapturedFrame(AnimationClip clip, float time, float weight, float stepBack, float surface)
        {
            Clip = clip;
            Time = time;
            Weight = weight;
            StepBack = stepBack;
            Surface = surface;
        }

        public AnimationClip Clip { get; }
        public float Time { get; }

        /// <summary>0 shows only the pose, 1 only the clip.</summary>
        public float Weight { get; }

        /// <summary>Meters the body gives way so a long strike does not go through the target.</summary>
        public float StepBack { get; }

        /// <summary>Meters from the fighter to the target. The striking foot stops there.</summary>
        public float Surface { get; }
    }
}
