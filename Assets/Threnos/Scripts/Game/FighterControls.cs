using Threnos.Combat;
using UnityEngine.InputSystem;

namespace Threnos.Game
{
    /// <summary>Collects button presses between ticks, so none is lost when a frame runs no tick.</summary>
    internal sealed class FighterControls
    {
        private readonly (InputAction Action, TouchButton Touch, FighterButtons Button)[] _buttons;
        private readonly InputActionMap _map;
        private readonly InputAction _left;
        private readonly InputAction _right;
        private readonly InputAction _down;
        private readonly InputAction _sidestep;
        private readonly TouchStick _stick;
        private FighterButtons _held;
        private FighterButtons _pressed;

        public FighterControls(InputActionAsset actions, TouchPad touch)
        {
            _map = actions.FindActionMap("Fighter", throwIfNotFound: true);
            _left = Find("Left");
            _right = Find("Right");
            _down = Find("Down");
            _sidestep = Find("Sidestep");
            _stick = touch.Stick;
            _buttons = new[]
            {
                (Find("Light"), touch.Light, FighterButtons.Light),
                (Find("Heavy"), touch.Heavy, FighterButtons.Heavy),
                (Find("Palm"), touch.Palm, FighterButtons.Palm),
                (Find("Guard"), touch.Guard, FighterButtons.Guard),
                (Find("Special1"), touch.Special1, FighterButtons.Special1),
                (Find("Special2"), touch.Special2, FighterButtons.Special2),
                (Find("Special3"), touch.Special3, FighterButtons.Special3),
            };
        }

        public void Enable() => _map.Enable();

        public void Disable()
        {
            _map.Disable();
            _held = FighterButtons.None;
            _pressed = FighterButtons.None;
        }

        /// <summary>Call once per rendered frame.</summary>
        /// <param name="facesLeft">
        /// Whether the fighter faces left on screen. A, D and the stick always mean the screen's left and right, and a
        /// sidestep always goes away from the camera, so both turn around with the fighter.
        /// </param>
        public void Collect(bool facesLeft)
        {
            _held = FighterButtons.None;
            var left = facesLeft ? FighterButtons.Forward : FighterButtons.Back;
            var right = facesLeft ? FighterButtons.Back : FighterButtons.Forward;
            var away = facesLeft ? FighterButtons.SidestepRight : FighterButtons.SidestepLeft;
            Read(_left, left);
            Read(_right, right);
            Read(_down, FighterButtons.Down);
            Read(_sidestep, away);
            if (_stick.Left) _held |= left;
            if (_stick.Right) _held |= right;
            if (_stick.Down) _held |= FighterButtons.Down;
            if (_stick.WasPushedUp) _pressed |= away;

            foreach (var (action, touch, button) in _buttons)
            {
                Read(action, button);
                if (touch.IsHeld) _held |= button;
                if (touch.WasPressed) _pressed |= button;
            }
        }

        /// <summary>Call once per tick. Each press is handed over only once.</summary>
        public FighterInput Take()
        {
            var input = new FighterInput(_held, _pressed);
            _pressed = FighterButtons.None;
            return input;
        }

        public void ForgetPresses() => _pressed = FighterButtons.None;

        private void Read(InputAction action, FighterButtons button)
        {
            if (action.IsPressed()) _held |= button;
            if (action.WasPressedThisFrame()) _pressed |= button;
        }

        private InputAction Find(string name) => _map.FindAction(name, throwIfNotFound: true);
    }
}
