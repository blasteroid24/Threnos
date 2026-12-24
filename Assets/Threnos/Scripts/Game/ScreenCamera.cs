using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Films the arena behind the menu, drifting slowly, and moves from there into the fight.
    /// During the fight it leaves the camera to <see cref="SideCamera"/>.
    /// </summary>
    internal sealed class ScreenCamera : MonoBehaviour
    {
        private const float DriftMeters = 0.16f;
        private const float DriftSeconds = 16f;

        [SerializeField] private Camera _camera;
        [SerializeField, Tooltip("From here it moves to the menu when the app opens.")] private CameraSpot _opening;
        [SerializeField] private CameraSpot _menu;

        private CameraSpot _spot;
        private Vector3 _fromPosition;
        private Quaternion _fromRotation;
        private Vector3 _toPosition;
        private Quaternion _toRotation;
        private float _moveSeconds;
        private float _moved;
        private float _drift;
        private bool _drifts;
        private bool _isFree = true;

        public Camera Camera => _camera;
        public bool IsMoving => _moved < _moveSeconds;

        public void CutToOpening() => Head(_opening, 0f);
        public void CutToMenu() => Head(_menu, 0f);
        public void MoveToMenu(float seconds) => Head(_menu, seconds);

        /// <summary>Ends exactly where the fight's own camera starts.</summary>
        public void MoveToFight(SideCamera sideCamera, Threnos.Combat.Fight fight, float seconds)
        {
            var from = _camera.transform.position;
            var rotation = _camera.transform.rotation;
            sideCamera.SnapTo(fight);
            Head(_camera.transform.position, _camera.transform.rotation, seconds);
            _camera.transform.SetPositionAndRotation(from, rotation);
            _fromPosition = from;
            _fromRotation = rotation;
            _drifts = false;
        }

        /// <summary>Gives the camera to the fight.</summary>
        public void Release()
        {
            _isFree = false;
            _moveSeconds = 0f;
            _moved = 0f;
        }

        /// <summary>Call once per rendered frame.</summary>
        public void Advance(float seconds)
        {
            if (!_isFree) return;

            _moved = Mathf.Min(_moved + seconds, _moveSeconds);
            var share = _moveSeconds > 0f ? _moved / _moveSeconds : 1f;
            var eased = share * share * share * (share * (share * 6f - 15f) + 10f);

            // The shape of the screen can change while the menu is open.
            if (_drifts) _toPosition = _spot.PositionFor(_camera);
            var position = Vector3.Lerp(_fromPosition, _toPosition, eased);
            var rotation = Quaternion.Slerp(_fromRotation, _toRotation, eased);
            if (_drifts)
            {
                _drift += seconds;
                var angle = _drift / DriftSeconds * 2f * Mathf.PI;
                position += rotation * new Vector3(Mathf.Sin(angle), 0.4f * Mathf.Sin(2f * angle), 0f) *
                    (DriftMeters * eased);
            }

            _camera.transform.SetPositionAndRotation(position, rotation);
        }

        private void Head(in CameraSpot spot, float seconds)
        {
            Head(spot.PositionFor(_camera), spot.Rotation, seconds);
            _spot = spot;

            // The drift starts from its middle, or the start of a move would jump.
            _drift = 0f;
            _drifts = true;
        }

        private void Head(Vector3 position, Quaternion rotation, float seconds)
        {
            _isFree = true;
            _fromPosition = _camera.transform.position;
            _fromRotation = _camera.transform.rotation;
            _toPosition = position;
            _toRotation = rotation;
            _moveSeconds = seconds;
            _moved = 0f;
        }
    }
}
