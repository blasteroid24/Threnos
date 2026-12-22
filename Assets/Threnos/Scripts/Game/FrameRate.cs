using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Phones default to 30 FPS; ask for one rendered frame per combat tick.</summary>
    internal static class FrameRate
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = CombatClock.TicksPerSecond;
        }
    }
}
