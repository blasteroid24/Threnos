using UnityEngine;

namespace Threnos.Game
{
    /// <summary>How long the phone worked on a picture, which the time between two pictures does not say: it also contains waiting.</summary>
    internal sealed class FrameCost
    {
        private readonly FrameTiming[] _timings = new FrameTiming[1];

        /// <summary>What the graphics chip needed, or 0 when the phone does not say.</summary>
        public double DrawingSeconds { get; private set; }

        /// <summary>What the game itself needed on the main thread, without waiting, or 0.</summary>
        public double ThinkingSeconds { get; private set; }

        /// <summary>Call once per rendered frame. The numbers belong to a frame shortly before.</summary>
        public void Read()
        {
            FrameTimingManager.CaptureFrameTimings();
            var isKnown = FrameTimingManager.GetLatestTimings(1, _timings) > 0;
            DrawingSeconds = isKnown ? _timings[0].gpuFrameTime / 1000 : 0;
            ThinkingSeconds = isKnown ? _timings[0].cpuMainThreadFrameTime / 1000 : 0;
        }
    }
}
