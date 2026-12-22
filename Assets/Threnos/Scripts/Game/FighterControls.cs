using Threnos.Combat;
using UnityEngine.InputSystem;

namespace Threnos.Game
{
    /// <summary>Collects button presses between ticks, so none is lost when a frame runs no tick.</summary>
    internal sealed class FighterControls
    {
        private readonly (InputAction Action, FighterButtons Button)[] _buttons;
        private readonly InputActionMap _map;
        private readonly InputAction _left;
        private readonly InputAction _right;
        private readonly InputAction _sidestep;
        private FighterButtons _held;
        private FighterButtons _pressed;

        public FighterControls(InputActionAsset actions)
        {
            _map = actions.FindActionMap("Fighter", throwIfNotFound: true);
            _left = Find("Left");
            _right = Find("Right");
            _sidestep = Find("Sidestep");
            _buttons = new[]
            {
                (Find("Down"), FighterButtons.Down),
                (Find("Light"), FighterButtons.Light),
                (Find("Heavy"), FighterButtons.Heavy),
                (Find("Palm"), FighterButtons.Palm),
                (Find("Guard"), FighterButtons.Guard),
                (Find("Special1"), FighterButtons.Special1),
                (Find("Special2"), FighterButtons.Special2),
                (Find("Special3"), FighterButtons.Special3),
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
        /// Whether the fighter faces left on screen. A and D always mean the screen's left and right, and a sidestep
        /// always goes away from the camera, so both turn around with the fighter.
        /// </param>
        public void Collect(bool facesLeft)
        {
            _held = FighterButtons.None;
            Read(_left, facesLeft ? FighterButtons.Forward : FighterButtons.Back);
            Read(_right, facesLeft ? FighterButtons.Back : FighterButtons.Forward);
            Read(_sidestep, facesLeft ? FighterButtons.SidestepRight : FighterButtons.SidestepLeft);
            foreach (var (action, button) in _buttons) Read(action, button);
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
