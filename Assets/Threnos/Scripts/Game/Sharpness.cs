using Threnos.Combat;

namespace Threnos.Game
{
    /// <summary>
    /// Decides with how many lines the fight is drawn. It begins with the most, and goes down a step when the graphics chip needs longer
    /// for a picture than there is time. It never goes up again by itself: a warm phone would go back and forth, and every change is a
    /// stutter.
    /// </summary>
    internal sealed class Sharpness
    {
        /// <summary>From 720 lines on, fewer are clearly seen.</summary>
        private static readonly int[] Steps = { 1080, 900, 720 };

        /// <summary>Long enough that a single effect or a loading arena does not count.</summary>
        private const float SecondsToLook = 2f;

        /// <summary>The rest of the frame is needed to show the picture.</summary>
        private const double MostDrawingSeconds = 0.92 / CombatClock.TicksPerSecond;

        /// <summary>A graphics chip with time to spare works slowly to save power. That is only bad when pictures come late.</summary>
        private const float MostFrameSeconds = 1.05f / CombatClock.TicksPerSecond;

        private int _step;
        private float _seconds;
        private double _drawing;
        private int _frames;

        public int Lines => Steps[_step];

        /// <param name="seconds">Since the last frame.</param>
        /// <param name="drawingSeconds">What the graphics chip needed for a picture, or 0 when the phone does not say.</param>
        /// <returns>True when <see cref="Lines"/> has changed.</returns>
        public bool Look(float seconds, double drawingSeconds)
        {
            if (_step == Steps.Length - 1 || drawingSeconds <= 0) return false;

            _seconds += seconds;
            _drawing += drawingSeconds;
            _frames++;
            if (_seconds < SecondsToLook) return false;

            var isSlow = _seconds / _frames > MostFrameSeconds && _drawing / _frames > MostDrawingSeconds;
            (_seconds, _drawing, _frames) = (0f, 0, 0);
            if (isSlow) _step++;
            return isSlow;
        }
    }
}
