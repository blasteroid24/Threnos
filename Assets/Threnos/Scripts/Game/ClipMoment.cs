using UnityEngine;

namespace Threnos.Game
{
    /// <summary>One moment of an animation clip.</summary>
    internal readonly struct ClipMoment
    {
        public ClipMoment(AnimationClip clip, float time, float step, int easeTicks, bool starts = false,
            FootRule feet = FootRule.Free)
        {
            Clip = clip;
            Time = time;
            Step = step;
            EaseTicks = easeTicks;
            Starts = starts;
            Feet = feet;
        }

        public AnimationClip Clip { get; }

        /// <summary>Seconds into the clip.</summary>
        public float Time { get; }

        /// <summary>Seconds of the clip that went by in this tick.</summary>
        public float Step { get; }

        /// <summary>How many ticks the body takes to go over to this clip from another.</summary>
        public int EaseTicks { get; }

        /// <summary>Whether the clip begins anew, even if it was already showing.</summary>
        public bool Starts { get; }

        /// <summary>Only for a fighter who plants the feet.</summary>
        public FootRule Feet { get; }
    }
}
