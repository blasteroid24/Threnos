namespace Threnos.Game
{
    /// <summary>One moment of a captured move, ready to show on a body.</summary>
    internal readonly struct CapturedFrame
    {
        public CapturedFrame(
            ClipMoment moment, ClipMoment rest, bool starts, float fadeOut, float stepBack, float surface)
        {
            Moment = moment;
            Rest = rest;
            Starts = starts;
            FadeOut = fadeOut;
            StepBack = stepBack;
            Surface = surface;
        }

        public ClipMoment Moment { get; }

        /// <summary>What the move settles into. Without a clip it settles into the pose.</summary>
        public ClipMoment Rest { get; }

        /// <summary>True on the first tick of the move. The body goes over to it from whatever it shows then.</summary>
        public bool Starts { get; }

        /// <summary>1 shows only the clip, 0 only what the move settles into.</summary>
        public float FadeOut { get; }

        /// <summary>Meters the body gives way so a long strike does not go through the target. Below 0 it steps in, so a
        /// short one reaches as far as combat says.</summary>
        public float StepBack { get; }

        /// <summary>Meters from the fighter to the target. Fists and feet stop there.</summary>
        public float Surface { get; }
    }
}
