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
        [SerializeField, Range(0f, 1f), Tooltip("How much hits shake the view. 0 turns it off.")]
        private float _shakeAmount = 1f;

        private Vector3 _middle;
        private Vector3 _side;
        private float _distance;
        private float _shake;
        private int _shakeTick;

        public Camera Camera => _camera;

        /// <summary>Whether the fighter looks toward the left of the screen, as after passing the dummy.</summary>
        public bool SeesFighterFacingLeft(TrainingFight fight) =>
            Vector3.Dot(_camera.transform.right, ToDummy(fight)) < 0f;

        public void SnapTo(TrainingFight fight)
        {
            _side = Vector3.Cross(Vector3.up, ToDummy(fight)).normalized;
            _shake = 0f;
            (_middle, _side, _distance) = Wanted(fight);
            Place();
        }

        public void ShowTick(TrainingFight fight)
        {
            _shakeTick++;
            _shake *= ShakeKeptPerTick;
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var kind = fight.Events[i].Kind;
                if (kind == CombatEventKind.HitLanded || kind == CombatEventKind.FinisherStarted ||
                    kind == CombatEventKind.FinisherStrike || kind == CombatEventKind.FinisherBurst)
                    _shake = fight.Events[i].Move.Hit.HitStop * ShakeMetersPerHitStop * _shakeAmount;
            }
        }

        public void Follow(TrainingFight fight, float seconds)
        {
            var (middle, side, distance) = Wanted(fight);
            var amount = 1f - Mathf.Exp(-seconds / _catchUpSeconds);
            _middle = Vector3.Lerp(_middle, middle, amount);
            _side = Vector3.Slerp(_side, side, amount);
            _distance = Mathf.Lerp(_distance, distance, amount);
            Place();
        }

        private static Vector3 ToDummy(TrainingFight fight) =>
            GroundSpace.ToWorld(fight.Dummy.Position) - GroundSpace.ToWorld(fight.Fighter.Position);

        private (Vector3 Middle, Vector3 Side, float Distance) Wanted(TrainingFight fight)
        {
            var toDummy = ToDummy(fight);
            var middle = GroundSpace.ToWorld(fight.Dummy.Position) - toDummy * 0.5f;

            // Stay on the side it is already on, or the view would spin around when a move passes the dummy.
            var side = Vector3.Cross(Vector3.up, toDummy).normalized;
            if (Vector3.Dot(side, _side) < 0f) side = -side;

            var halfView = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * _camera.aspect;
            var distance = Mathf.Max(_nearest, (toDummy.magnitude * 0.5f + _sideMargin) / halfView);
            if (fight.Fighter.Action == FighterAction.Finisher) distance *= FinisherDistance;
            return (middle, side, distance);
        }

        private void Place()
        {
            var position = _middle + _side * _distance + Vector3.up * _height;
            var target = _middle + Vector3.up * _lookHeight;
            var rotation = Quaternion.LookRotation(target - position, Vector3.up);

            // Mostly up and down, switching each tick: reads as weight, not as a wobble.
            var direction = (_shakeTick & 1) == 0 ? 1f : -1f;
            position += rotation * new Vector3(0.35f * _shake * direction, _shake * direction, 0f);
            _camera.transform.SetPositionAndRotation(position, rotation);
        }
    }
}
