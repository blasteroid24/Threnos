using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The thin line that fills while the game loads. It only shows what is really done.</summary>
    internal sealed class LoadingLine
    {
        /// <summary>Where the line stands when the fight's scene is there, and the arena around it is not.</summary>
        public const float FightShare = 0.4f;

        /// <summary>Where it stands when the arena is there too. The rest is for drawing the effects once.</summary>
        public const float ArenaShare = 0.85f;

        /// <summary>Unity counts to here, and does the rest in the frame that opens the scene.</summary>
        private const float LoadedProgress = 0.9f;

        private readonly VisualElement _fill;

        /// <param name="fill">The name of the part that grows.</param>
        public LoadingLine(VisualElement root, string fill = "loading-fill")
        {
            _fill = root.Q(fill);
        }

        /// <summary>How much of a scene is loaded, from 0 to 1.</summary>
        public static float ShareOf(AsyncOperation loading) => Mathf.Clamp01(loading.progress / LoadedProgress);

        /// <param name="share">0 is empty, 1 is full.</param>
        public void Show(float share) => _fill.style.width = Length.Percent(100f * share);
    }
}
