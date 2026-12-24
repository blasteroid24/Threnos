using UnityEngine;

namespace Threnos.Game
{
    /// <summary>When what can be seen in the opening of the app. Every amount goes from 0, not there, to 1.</summary>
    internal sealed class IntroTimeline
    {
        public const float LightSeconds = 1f;
        public const float CrackStart = 1.1f;
        public const float CrackSeconds = 0.4f;

        /// <summary>The moment the light in the crack passes the middle of the screen, where the name stands.</summary>
        public const float NameStart = 1.3f;
        public const float NameFadeSeconds = 0.3f;
        public const float NameSeconds = 3.6f;
        public const float NameLeaveSeconds = 0.6f;
        public const float DarkSeconds = 0.2f;
        public const float StudioFadeSeconds = 0.5f;
        public const float StudioSeconds = 2.1f;
        public const float StudioLeaveSeconds = 0.5f;
        public const float RingSeconds = 2.4f;
        public const float LineFadeSeconds = 0.4f;
        public const float LiftSeconds = 0.9f;

        private float _time;
        private float _leaving;
        private bool _isSkipped;
        private float _line;

        public IntroStep Step { get; private set; } = IntroStep.Name;

        /// <summary>True only for the step of time in which the bell is struck.</summary>
        public bool Tolls { get; private set; }

        public float Light => Step == IntroStep.Name ? Rise(0f, LightSeconds) * Stay(NameLeaveSeconds) : 0f;

        /// <summary>How far down the light has run in the crack.</summary>
        public float Crack => Step == IntroStep.Name ? Rise(CrackStart, CrackSeconds) : 0f;

        public float Name => Step == IntroStep.Name ? Rise(NameStart, NameFadeSeconds) * Stay(NameLeaveSeconds) : 0f;

        public float Studio =>
            Step == IntroStep.Studio ? Rise(0f, StudioFadeSeconds) * Stay(StudioLeaveSeconds) : 0f;

        /// <summary>How far the ring of sound has spread. It has almost come to rest when the heaviest loading ends.</summary>
        public float Ring => Step == IntroStep.Studio ? 1f - Mathf.Pow(1f - Rise(0f, RingSeconds), 3f) : 0f;

        /// <summary>The line that says the game still loads. It only comes if that takes longer than the words.</summary>
        public float Line => _line * Stay(StudioLeaveSeconds);

        /// <summary>How much of the dark still lies over the menu.</summary>
        public float Cover => Step switch
        {
            IntroStep.Lifting => 1f - Rise(0f, LiftSeconds),
            IntroStep.Over => 0f,
            _ => 1f,
        };

        /// <summary>Goes on to the next step as soon as possible. Loading is never skipped.</summary>
        public void Skip()
        {
            if (Step is IntroStep.Name or IntroStep.Studio) _isSkipped = true;
        }

        /// <param name="fightIsHere">Whether the fight's scene has taken the place of the first one.</param>
        /// <param name="gameIsReady">Whether the menu could be shown.</param>
        public void Advance(float seconds, bool fightIsHere, bool gameIsReady)
        {
            var before = _time;
            var isRead = _isSkipped || _time >= (Step == IntroStep.Name ? NameSeconds : StudioSeconds);
            var leaves = isRead && (Step == IntroStep.Name || (Step == IntroStep.Studio && gameIsReady));

            // While something leaves, it stays as bright as it was when it began to.
            if (!leaves) _time += seconds;
            Tolls = Step == IntroStep.Name && before < CrackStart && _time >= CrackStart;
            switch (Step)
            {
                case IntroStep.Name:
                    if (leaves) Leave(seconds, NameLeaveSeconds, IntroStep.Dark);
                    break;
                case IntroStep.Dark:
                    if (fightIsHere && _time >= DarkSeconds) Go(IntroStep.Studio);
                    break;
                case IntroStep.Studio:
                    if (leaves) Leave(seconds, StudioLeaveSeconds, IntroStep.Lifting);
                    else if (isRead) _line = Mathf.MoveTowards(_line, 1f, seconds / LineFadeSeconds);
                    break;
                case IntroStep.Lifting:
                    if (_time >= LiftSeconds) Go(IntroStep.Over);
                    break;
            }
        }

        private void Leave(float seconds, float duration, IntroStep next)
        {
            _leaving += seconds;
            if (_leaving >= duration) Go(next);
        }

        private void Go(IntroStep next)
        {
            Step = next;
            _time = 0f;
            _leaving = 0f;
            _isSkipped = false;
            _line = 0f;
        }

        private float Rise(float start, float duration) => Mathf.SmoothStep(0f, 1f, (_time - start) / duration);

        private float Stay(float duration) => 1f - Mathf.SmoothStep(0f, 1f, _leaving / duration);
    }
}
