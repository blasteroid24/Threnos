using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// Finds the button a finger or the mouse is on. A press counts when it is let go on the same button, so a slip can
    /// still be taken back, and the finger that opens a screen never presses something on it.
    /// </summary>
    internal sealed class ScreenButtons : ITouchTarget
    {
        public const string ButtonClass = "button";
        private const string PressedClass = "pressed";
        private const int Nobody = -1;

        private VisualElement[] _buttons = System.Array.Empty<VisualElement>();
        private VisualElement _held;
        private Vector2 _at;
        private int _finger = Nobody;

        /// <summary>The button that was pressed since the last frame, or null.</summary>
        public VisualElement Pressed { get; private set; }

        public bool IsShown { get; set; }

        /// <summary>Only these can be pressed from now on.</summary>
        public void Use(VisualElement[] buttons)
        {
            LetGo();
            _buttons = buttons;
        }

        public void StartFrame() => Pressed = null;

        public void Press(int finger, Vector2 at)
        {
            if (_held != null) return;

            foreach (var button in _buttons)
            {
                if (!button.worldBound.Contains(at)) continue;

                _held = button;
                _finger = finger;
                _at = at;
                button.AddToClassList(PressedClass);
                return;
            }
        }

        public void Move(int finger, Vector2 at)
        {
            if (finger != _finger) return;

            _at = at;
            _held.EnableInClassList(PressedClass, _held.worldBound.Contains(at));
        }

        public void Release(int finger)
        {
            if (finger != _finger) return;

            if (_held.worldBound.Contains(_at)) Pressed = _held;
            LetGo();
        }

        public void ReleaseAll() => LetGo();

        private void LetGo()
        {
            _held?.RemoveFromClassList(PressedClass);
            _held = null;
            _finger = Nobody;
        }
    }
}
