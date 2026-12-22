using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// Passes the fingers on the touch screen to the pad. A new touch is one with a new id or start time, because a tap
    /// that starts and ends within one slow frame never shows up as pressed.
    /// </summary>
    internal sealed class TouchReader
    {
        private readonly TouchPad _pad;
        private readonly (int Id, double Start)[] _seen = new (int, double)[TouchPad.MostFingers];
        private Touchscreen _screen;

        public TouchReader(TouchPad pad)
        {
            _pad = pad;
        }

        /// <summary>Call once per rendered frame.</summary>
        public void Read(IPanel panel)
        {
            _pad.StartFrame();
            if (Touchscreen.current != _screen) SwitchTo(Touchscreen.current);
            if (_screen == null) return;

            var count = Mathf.Min(_screen.touches.Count, TouchPad.MostFingers);
            for (var i = 0; i < count; i++)
            {
                var touch = _screen.touches[i];
                var identity = IdentityOf(touch);
                if (identity != _seen[i])
                {
                    _seen[i] = identity;
                    _pad.Press(i, ToPanel(panel, touch.startPosition.ReadValue()));
                }

                if (touch.isInProgress) _pad.Move(i, ToPanel(panel, touch.position.ReadValue()));
                else _pad.Release(i);
            }
        }

        /// <summary>Touches that are already over are remembered, or they would count as new ones.</summary>
        public void Forget()
        {
            _pad.ReleaseAll();
            SwitchTo(null);
        }

        private void SwitchTo(Touchscreen screen)
        {
            _screen = screen;
            _pad.IsShown = screen != null;
            _pad.ReleaseAll();
            if (screen == null) return;

            var count = Mathf.Min(screen.touches.Count, TouchPad.MostFingers);
            for (var i = 0; i < count; i++)
                _seen[i] = screen.touches[i].isInProgress ? default : IdentityOf(screen.touches[i]);
        }

        private static (int Id, double Start) IdentityOf(TouchControl touch) =>
            (touch.touchId.ReadValue(), touch.startTime.ReadValue());

        private static Vector2 ToPanel(IPanel panel, Vector2 screenPoint) =>
            RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPoint.x, Screen.height - screenPoint.y));
    }
}
