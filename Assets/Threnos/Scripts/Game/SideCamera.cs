using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Watches the fight from the side and keeps both fighters in view.</summary>
    internal sealed class SideCamera : MonoBehaviour
    {
        private const float ShakeKeptPerTick = 0.8f;
        private const float ShakeMetersPerHitStop = 0.0055f;
        private const float FinisherDistance = 0.9f;
        private const float BlockedShare = 0.5f;

        [SerializeField] private Camera _camera;
        [SerializeField, Tooltip("Meters between the camera and the fight when they stand close.")]
        private float _nearest = 4.6f;
        [SerializeField, Tooltip("Empty space kept on each side of the fighters, in meters.")]
        private float _sideMargin = 1.3f;
        [SerializeField] private float _height = 1.35f;
        [SerializeField, Tooltip("The height it looks at. Higher leaves more floor below the fighters.")]
        private float _lookHeight = 1.12f;
        [SerializeField, Tooltip("Seconds it takes to catch up. The delay is what makes a sidestep visible.")]
        private float _catchUpSeconds = 0.22f;
        [SerializeField, Tooltip("How far from the middle of the arena it can go before it meets a wall. 0 is no limit.")]
        private float _farthestOut;
        [SerializeField, Range(0f, 1f), Tooltip("How much hits shake the view. 0 turns it off.")]
        private float _shakeAmount = 1f;

        private Vector3 _middle;
        private Vector3 _side;
        private float _distance;
        private float _shake;
        private int _shakeTick;

        public Camera Camera => _camera;

        /// <summary>The player's own choice: 0 is a still camera, 1 is all of it.</summary>
        public float ShakeShare { get; set; } = 1f;

        /// <summary>Whether the fighter looks toward the left of the screen, as after passing the opponent.</summary>
        public bool SeesFighterFacingLeft(Fight fight) =>
            Vector3.Dot(_camera.transform.right, ToOpponent(fight)) < 0f;

        public void SnapTo(Fight fight)
        {
            _side = Vector3.Cross(Vector3.up, ToOpponent(fight)).normalized;
            _shake = 0f;
            (_middle, _side, _distance) = Wanted(fight);
            Place();
        }

        public void ShowTick(Fight fight)
        {
            _shakeTick++;
            _shake *= ShakeKeptPerTick;
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var kind = fight.Events[i].Kind;
                if (kind == CombatEventKind.HitBlocked)
                    _shake = fight.Events[i].Move.Hit.HitStop * ShakeMetersPerHitStop * BlockedShare * _shakeAmount * ShakeShare;
                else if (kind == CombatEventKind.HitLanded || kind == CombatEventKind.FinisherStarted ||
                    kind == CombatEventKind.FinisherStrike || kind == CombatEventKind.FinisherBurst)
                    _shake = fight.Events[i].Move.Hit.HitStop * ShakeMetersPerHitStop * _shakeAmount * ShakeShare;
            }
        }

        public void Follow(Fight fight, float seconds)
        {
            var (middle, side, distance) = Wanted(fight);
            var amount = 1f - Mathf.Exp(-seconds / _catchUpSeconds);
            _middle = Vector3.Lerp(_middle, middle, amount);
            _side = Vector3.Slerp(_side, side, amount);
            _distance = Mathf.Lerp(_distance, distance, amount);
            Place();
        }

        private static Vector3 ToOpponent(Fight fight) =>
            GroundSpace.ToWorld(fight.Opponent.Position) - GroundSpace.ToWorld(fight.Fighter.Position);

        private (Vector3 Middle, Vector3 Side, float Distance) Wanted(Fight fight)
        {
            var toOpponent = ToOpponent(fight);
            var middle = GroundSpace.ToWorld(fight.Opponent.Position) - toOpponent * 0.5f;

            // Stay on the side it is already on, or the view would spin around when a move passes the opponent.
            var side = Vector3.Cross(Vector3.up, toOpponent).normalized;
            if (Vector3.Dot(side, _side) < 0f) side = -side;

            var halfView = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * _camera.aspect;
            var distance = Mathf.Max(_nearest, (toOpponent.magnitude * 0.5f + _sideMargin) / halfView);
            if (fight.IsInFinisher) distance *= FinisherDistance;
            return (middle, side, distance);
        }

        private void Place()
        {
            var position = _middle + _side * _distance;
            if (_farthestOut > 0f) position = Vector3.ClampMagnitude(position, _farthestOut);
            position += Vector3.up * _height;
            var target = _middle + Vector3.up * _lookHeight;
            var rotation = Quaternion.LookRotation(target - position, Vector3.up);

            // Mostly up and down, switching each tick: reads as weight, not as a wobble.
            var direction = (_shakeTick & 1) == 0 ? 1f : -1f;
            position += rotation * new Vector3(0.35f * _shake * direction, _shake * direction, 0f);
            _camera.transform.SetPositionAndRotation(position, rotation);
        }
    }
}
