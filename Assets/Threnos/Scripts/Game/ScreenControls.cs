using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>What can be done on a screen with a finger, the mouse, Enter, Escape and the phone's back button.</summary>
    internal sealed class ScreenControls
    {
        /// <summary>One more than the fingers have.</summary>
        private const int MouseFinger = TouchPad.MostFingers;

        /// <summary>How far a stick has to go before it counts.</summary>
        private const float Pushed = 0.5f;

        private readonly ScreenButtons _buttons = new ScreenButtons();
        private readonly TouchReader _touchReader;
        private readonly InputActionMap _map;
        private readonly InputAction _submit;
        private readonly InputAction _cancel;
        private readonly InputAction _navigate;
        private int _direction;

        public ScreenControls(InputActionAsset actions)
        {
            _touchReader = new TouchReader(_buttons);
            _map = actions.FindActionMap("UI", throwIfNotFound: true);
            _submit = _map.FindAction("Submit", throwIfNotFound: true);
            _cancel = _map.FindAction("Cancel", throwIfNotFound: true);
            _navigate = _map.FindAction("Navigate", throwIfNotFound: true);
        }

        public bool HasTouch => _buttons.IsShown;

        /// <summary>Whether the way back was asked for. On Android the back button arrives as Escape.</summary>
        public bool GoesBack => _cancel.WasPressedThisFrame();

        /// <summary>Whether the screen's main button was pressed from the keyboard.</summary>
        public bool Confirms => _submit.WasPressedThisFrame();

        /// <summary>Whether the screen was touched since the last frame, wherever that was.</summary>
        public bool IsTouched => _buttons.WasTouched;

        /// <summary>1 when the way to the right was pressed in this frame, -1 to the left, otherwise 0.</summary>
        public int Steps { get; private set; }

        /// <summary>The button that was pressed since the last frame, or null.</summary>
        public VisualElement Pressed => _buttons.Pressed;

        public void Enable() => _map.Enable();

        public void Disable()
        {
            _touchReader.Forget();
            _map.Disable();
        }

        /// <summary>Only these can be pressed from now on.</summary>
        public void Use(VisualElement[] buttons) => _buttons.Use(buttons);

        /// <summary>Call once per rendered frame.</summary>
        public void Read(IPanel panel)
        {
            _touchReader.Read(panel);
            var side = _navigate.ReadValue<Vector2>().x;
            var direction = side > Pushed ? 1 : side < -Pushed ? -1 : 0;
            Steps = direction == _direction ? 0 : direction;
            _direction = direction;
            var mouse = Mouse.current;
            if (mouse == null) return;

            var at = TouchReader.ToPanel(panel, mouse.position.ReadValue());
            if (mouse.leftButton.wasPressedThisFrame) _buttons.Press(MouseFinger, at);
            if (mouse.leftButton.isPressed) _buttons.Move(MouseFinger, at);
            else _buttons.Release(MouseFinger);
        }
    }
}
