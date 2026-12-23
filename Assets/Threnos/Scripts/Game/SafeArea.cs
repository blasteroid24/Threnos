using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Keeps an element inside the part of the screen without notch, corners and gesture bar.</summary>
    internal sealed class SafeArea
    {
        private readonly VisualElement _element;
        private Rect _shownArea;
        private Vector2Int _shownScreen;

        public SafeArea(VisualElement element)
        {
            _element = element;
        }

        /// <summary>Every frame, because turning the phone around moves it.</summary>
        public void Keep()
        {
            var area = Screen.safeArea;
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (area == _shownArea && screen == _shownScreen) return;

            _shownArea = area;
            _shownScreen = screen;
            _element.style.left = Length.Percent(100f * area.xMin / screen.x);
            _element.style.right = Length.Percent(100f * (screen.x - area.xMax) / screen.x);
            _element.style.top = Length.Percent(100f * (screen.y - area.yMax) / screen.y);
            _element.style.bottom = Length.Percent(100f * area.yMin / screen.y);
        }
    }
}
