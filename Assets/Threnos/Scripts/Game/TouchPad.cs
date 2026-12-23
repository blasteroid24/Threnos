using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Decides what each finger on the screen holds. A finger keeps what it landed on until it lifts.
    /// </summary>
    internal sealed class TouchPad : ITouchTarget
    {
        public const int MostFingers = 10;

        /// <summary>A touch slightly beside a button still counts, because thumbs cover what they aim at.</summary>
        private const float Forgiveness = 1.25f;
        private const int NoFinger = -1;

        private readonly TouchButton[] _heldBy = new TouchButton[MostFingers];
        private readonly TouchButton[] _buttons;
        private int _stickFinger = NoFinger;

        public TouchPad()
        {
            _buttons = new[]
            {
                Light, Heavy, Palm, Guard, Special1, Special2, Special3, FillPower, SlowMotion, ShowBoxes, Reset,
            };
        }

        public TouchStick Stick { get; } = new TouchStick();
        public TouchButton Light { get; } = new TouchButton();
        public TouchButton Heavy { get; } = new TouchButton();
        public TouchButton Palm { get; } = new TouchButton();
        public TouchButton Guard { get; } = new TouchButton();
        public TouchButton Special1 { get; } = new TouchButton();
        public TouchButton Special2 { get; } = new TouchButton();
        public TouchButton Special3 { get; } = new TouchButton();
        public TouchButton FillPower { get; } = new TouchButton();
        public TouchButton SlowMotion { get; } = new TouchButton();
        public TouchButton ShowBoxes { get; } = new TouchButton();
        public TouchButton Reset { get; } = new TouchButton();

        public IReadOnlyList<TouchButton> Buttons => _buttons;

        /// <summary>Whether there is a touch screen to press these on.</summary>
        public bool IsShown { get; set; }

        /// <summary>The part of the screen where a thumb becomes the stick.</summary>
        public Rect StickZone { get; set; }

        public bool StickIsHeld => _stickFinger != NoFinger;

        /// <summary>Call once per rendered frame, before the fingers.</summary>
        public void StartFrame()
        {
            Stick.StartFrame();
            foreach (var button in _buttons) button.StartFrame();
        }

        public void Press(int finger, Vector2 at)
        {
            Release(finger);
            var button = ButtonAt(at);
            if (button != null)
            {
                _heldBy[finger] = button;
                button.Press();
            }
            else if (!StickIsHeld && StickZone.Contains(at))
            {
                _stickFinger = finger;
                Stick.Press(at);
            }
        }

        public void Move(int finger, Vector2 at)
        {
            if (finger == _stickFinger) Stick.Move(at);
        }

        public void Release(int finger)
        {
            if (finger == _stickFinger)
            {
                _stickFinger = NoFinger;
                Stick.Release();
            }

            if (_heldBy[finger] == null) return;

            _heldBy[finger].Release();
            _heldBy[finger] = null;
        }

        public void ReleaseAll()
        {
            for (var finger = 0; finger < MostFingers; finger++) Release(finger);
        }

        private TouchButton ButtonAt(Vector2 point)
        {
            TouchButton nearest = null;
            var least = Forgiveness;
            foreach (var button in _buttons)
            {
                var distance = button.DistanceFrom(point);
                if (distance > least) continue;

                least = distance;
                nearest = button;
            }

            return nearest;
        }
    }
}
