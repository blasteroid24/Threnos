using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Counts rendered frames, to see on a real phone whether the game holds 60 a second.</summary>
    internal sealed class FrameMeter
    {
        private const float WindowSeconds = 1f;

        private float _seconds;
        private float _slowest;
        private int _frames;

        public int FramesPerSecond { get; private set; }

        /// <summary>The longest frame of the last second. A single long one is a visible stutter.</summary>
        public int SlowestMilliseconds { get; private set; }

        /// <returns>True when there are new results.</returns>
        public bool Add(float seconds)
        {
            _frames++;
            _seconds += seconds;
            _slowest = Mathf.Max(_slowest, seconds);
            if (_seconds < WindowSeconds) return false;

            FramesPerSecond = Mathf.RoundToInt(_frames / _seconds);
            SlowestMilliseconds = Mathf.RoundToInt(_slowest * 1000f);
            _frames = 0;
            _seconds = 0f;
            _slowest = 0f;
            return true;
        }
    }
}
