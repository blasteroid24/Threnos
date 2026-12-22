using UnityEngine.InputSystem;

namespace Threnos.Game
{
    /// <summary>The training room's own keys and buttons. They are not part of the fight.</summary>
    internal sealed class TestControls
    {
        private readonly InputActionMap _map;
        private readonly TouchPad _touch;
        private readonly InputAction _fillPower;
        private readonly InputAction _loseHealth;
        private readonly InputAction _clearMarks;
        private readonly InputAction _slowMotion;
        private readonly InputAction _stepTick;
        private readonly InputAction _showBoxes;
        private readonly InputAction _pause;
        private readonly InputAction _reset;

        public TestControls(InputActionAsset actions, TouchPad touch)
        {
            _touch = touch;
            _map = actions.FindActionMap("TestControls", throwIfNotFound: true);
            _fillPower = _map.FindAction("FillPower", throwIfNotFound: true);
            _loseHealth = _map.FindAction("LoseHealth", throwIfNotFound: true);
            _clearMarks = _map.FindAction("ClearMarks", throwIfNotFound: true);
            _slowMotion = _map.FindAction("SlowMotion", throwIfNotFound: true);
            _stepTick = _map.FindAction("StepTick", throwIfNotFound: true);
            _showBoxes = _map.FindAction("ShowBoxes", throwIfNotFound: true);
            _pause = _map.FindAction("Pause", throwIfNotFound: true);
            _reset = _map.FindAction("Reset", throwIfNotFound: true);
        }

        public bool FillPower => _fillPower.WasPressedThisFrame() || _touch.FillPower.WasPressed;
        public bool LoseHealth => _loseHealth.WasPressedThisFrame();
        public bool ClearMarks => _clearMarks.WasPressedThisFrame();
        public bool SlowMotion => _slowMotion.WasPressedThisFrame() || _touch.SlowMotion.WasPressed;
        public bool StepTick => _stepTick.WasPressedThisFrame();
        public bool ShowBoxes => _showBoxes.WasPressedThisFrame() || _touch.ShowBoxes.WasPressed;
        public bool Pause => _pause.WasPressedThisFrame();
        public bool Reset => _reset.WasPressedThisFrame() || _touch.Reset.WasPressed;

        public void Enable() => _map.Enable();
        public void Disable() => _map.Disable();
    }
}
