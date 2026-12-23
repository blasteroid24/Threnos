using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Shows the dummy: always the same pose, warming up in color for a moment when it is hit,
    /// and tipping over when it is beaten.</summary>
    internal sealed class DummyView : MonoBehaviour
    {
        private const int FlashTicks = 9;
        private const float FlashStrength = 0.8f;
        private const int FallTicks = 32;
        private const float FallAngle = 86f;
        private const float LyingHeight = 0.14f;
        private const float MiddleHeight = 0.9f;

        [SerializeField] private PlaceholderBody _body;
        [SerializeField, Tooltip("Stays flat on the floor when the body falls.")] private Transform _shadow;
        [SerializeField] private Renderer[] _renderers;
        [SerializeField] private Material _normal;
        [SerializeField] private Color _hit = new Color(1f, 0.6f, 0.12f);
        [SerializeField] private Color _specialHit = new Color(0.05f, 0.72f, 0.68f);

        private MaterialPropertyBlock _properties;
        private int _colorId;
        private Color _color;
        private Color _flash;
        private int _flashLeft;
        private Quaternion _standing;
        private Quaternion _shadowFlat;
        private float _shadowHeight;
        private Vector3 _fallAxis;
        private int _fallTick;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _colorId = Shader.PropertyToID("_BaseColor");
            _color = _normal.GetColor(_colorId);
            _standing = transform.rotation;
            _shadowFlat = _shadow.rotation;
            _shadowHeight = _shadow.position.y;
        }

        public void ResetTo(TrainingFight fight)
        {
            transform.SetPositionAndRotation(GroundSpace.ToWorld(fight.Dummy.Position), _standing);
            PlaceShadow();
            _fallTick = 0;
            _body.Apply(PlaceholderPoses.DummyStand);
            _flashLeft = 0;
            Paint(_color);
        }

        public void ShowTick(TrainingFight fight)
        {
            if (fight.Dummy.IsDown && fight.HitStop == 0 && fight.Fighter.Action != FighterAction.Finisher) Fall(fight);

            if (_flashLeft > 0)
            {
                _flashLeft--;
                Paint(Color.Lerp(_color, _flash, FlashStrength * _flashLeft / FlashTicks));
            }

            for (var i = 0; i < fight.Events.Count; i++)
            {
                var combatEvent = fight.Events[i];
                if (combatEvent.Damage == 0) continue;

                _flashLeft = FlashTicks;
                _flash = combatEvent.Move.IsSpecial ? _specialHit : _hit;
                Paint(Color.Lerp(_color, _flash, FlashStrength));
            }
        }

        /// <summary>Straight back, away from the fighter, faster and faster like anything that tips over.</summary>
        private void Fall(TrainingFight fight)
        {
            if (_fallTick == FallTicks) return;

            var stand = GroundSpace.ToWorld(fight.Dummy.Position);
            if (_fallTick == 0)
                _fallAxis = Vector3.Cross(Vector3.up, stand - GroundSpace.ToWorld(fight.Fighter.Position));
            _fallTick++;
            var progress = _fallTick / (float)FallTicks;
            progress *= progress;
            transform.SetPositionAndRotation(
                stand + Vector3.up * (LyingHeight * progress),
                Quaternion.AngleAxis(FallAngle * progress, _fallAxis) * _standing);
            PlaceShadow();
        }

        /// <summary>On the floor, under the middle of the body.</summary>
        private void PlaceShadow()
        {
            var middle = transform.TransformPoint(Vector3.up * MiddleHeight);
            _shadow.SetPositionAndRotation(new Vector3(middle.x, _shadowHeight, middle.z), _shadowFlat);
        }

        private void Paint(Color color)
        {
            _properties.SetColor(_colorId, color);
            foreach (var part in _renderers) part.SetPropertyBlock(_properties);
        }
    }
}
