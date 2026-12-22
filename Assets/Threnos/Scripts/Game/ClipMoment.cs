using UnityEngine;

namespace Threnos.Game
{
    /// <summary>One moment of an animation clip.</summary>
    internal readonly struct ClipMoment
    {
        public ClipMoment(AnimationClip clip, float time, float step, int easeTicks)
        {
            Clip = clip;
            Time = time;
            Step = step;
            EaseTicks = easeTicks;
        }

        public AnimationClip Clip { get; }

        /// <summary>Seconds into the clip.</summary>
        public float Time { get; }

        /// <summary>Seconds of the clip that went by in this tick.</summary>
        public float Step { get; }

        /// <summary>How many ticks the body takes to go over to this clip from another.</summary>
        public int EaseTicks { get; }
    }
}
