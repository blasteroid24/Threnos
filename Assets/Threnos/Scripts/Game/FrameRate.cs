using System;
using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Phones default to 30 FPS; ask for one rendered frame per combat tick. A phone can only show whole parts of what its screen does, and
    /// Unity rounds down: asked for 60, a screen with 90 Hz would show 45 and one with 144 Hz only 48. Then the next rate above 60 is right.
    /// </summary>
    internal static class FrameRate
    {
        /// <summary>Screens change their rate while the game runs, to save power or because they are asked to.</summary>
        private const float SecondsBetweenLooks = 1f;

        private static float _nextLook;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            QualitySettings.vSyncCount = 0;
            _nextLook = 0f;
            Keep();
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidScreen.Ask(CombatClock.TicksPerSecond);
#endif
        }

        /// <summary>Call in every rendered frame.</summary>
        public static void Keep()
        {
            if (Time.realtimeSinceStartup < _nextLook) return;

            _nextLook = Time.realtimeSinceStartup + SecondsBetweenLooks;
            var wanted = Application.isMobilePlatform ? For(ScreenRate) : CombatClock.TicksPerSecond;
            if (Application.targetFrameRate != wanted) Application.targetFrameRate = wanted;
        }

        /// <summary>How often the screen shows a new picture, each second.</summary>
        public static double ScreenRate => Screen.currentResolution.refreshRateRatio.value;

        /// <summary>Whether every tick is seen equally long. If not, the bodies have to be shown between two ticks as well.</summary>
        public static bool FitsTicks => Fits(Application.targetFrameRate);

        internal static bool Fits(int picturesPerSecond) => picturesPerSecond % CombatClock.TicksPerSecond == 0;

        /// <summary>The lowest rate that the screen can show evenly and that is not below the ticks of the fight.</summary>
        internal static int For(double screenRate)
        {
            var rounded = (int)Math.Round(screenRate);
            var pictures = rounded / CombatClock.TicksPerSecond;
            return pictures < 1 ? CombatClock.TicksPerSecond : rounded / pictures;
        }
    }
}
