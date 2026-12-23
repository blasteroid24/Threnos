using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>What can be pressed once a match is over. A finger counts as a click.</summary>
    internal sealed class MatchControls
    {
        private readonly InputActionMap _map;
        private readonly InputAction _submit;
        private readonly InputAction _click;
        private readonly InputAction _point;

        public MatchControls(InputActionAsset actions)
        {
            _map = actions.FindActionMap("UI", throwIfNotFound: true);
            _submit = _map.FindAction("Submit", throwIfNotFound: true);
            _click = _map.FindAction("Click", throwIfNotFound: true);
            _point = _map.FindAction("Point", throwIfNotFound: true);
        }

        public void Enable() => _map.Enable();

        public bool Presses(VisualElement button)
        {
            if (_submit.WasPressedThisFrame()) return true;
            return _click.WasPressedThisFrame() &&
                button.worldBound.Contains(TouchReader.ToPanel(button.panel, _point.ReadValue<Vector2>()));
        }
    }
}
