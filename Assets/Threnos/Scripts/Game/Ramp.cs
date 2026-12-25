using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Soft steps between two frames.</summary>
    internal static class Ramp
    {
        /// <returns>0 until the first frame, 1 from the second on.</returns>
        public static float Up(float frame, float from, float to) => Mathf.SmoothStep(0f, 1f, (frame - from) / (to - from));

        /// <summary>Goes up, stays, and goes down again.</summary>
        public static float UpAndDown(float frame, float leaves, float arrives, float turns, float home) =>
            Up(frame, leaves, arrives) * (1f - Up(frame, turns, home));

        /// <summary>A kick: there within a tick, and slowly back.</summary>
        public static float Kick(float frame, float at, float ticks) =>
            frame < at ? 0f : 1f - Mathf.SmoothStep(0f, 1f, (frame - at) / ticks);
    }
}
