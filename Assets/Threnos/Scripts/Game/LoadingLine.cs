using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The thin line that fills while the game loads. It only shows what is really done.</summary>
    internal sealed class LoadingLine
    {
        /// <summary>How much of the line belongs to loading the arena. The rest is for drawing the effects once.</summary>
        public const float ArenaShare = 0.85f;

        private readonly VisualElement _fill;

        public LoadingLine(VisualElement root)
        {
            _fill = root.Q("loading-fill");
        }

        /// <param name="share">0 is empty, 1 is full.</param>
        public void Show(float share) => _fill.style.width = Length.Percent(100f * share);
    }
}
