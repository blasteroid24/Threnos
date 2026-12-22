using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Shows the dummy: always the same pose, warming up in color for a moment when it is hit.</summary>
    internal sealed class DummyView : MonoBehaviour
    {
        private const int FlashTicks = 9;
        private const float FlashStrength = 0.8f;

        [SerializeField] private PlaceholderBody _body;
        [SerializeField] private Renderer[] _renderers;
        [SerializeField] private Material _normal;
        [SerializeField] private Color _hit = new Color(1f, 0.6f, 0.12f);
        [SerializeField] private Color _specialHit = new Color(0.05f, 0.72f, 0.68f);

        private MaterialPropertyBlock _properties;
        private int _colorId;
        private Color _color;
        private Color _flash;
        private int _flashLeft;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _colorId = Shader.PropertyToID("_BaseColor");
            _color = _normal.GetColor(_colorId);
        }

        public void ResetTo(TrainingFight fight)
        {
            transform.position = GroundSpace.ToWorld(fight.Dummy.Position);
            _body.Apply(PlaceholderPoses.DummyStand);
            _flashLeft = 0;
            Paint(_color);
        }

        public void ShowTick(TrainingFight fight)
        {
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

        private void Paint(Color color)
        {
            _properties.SetColor(_colorId, color);
            foreach (var part in _renderers) part.SetPropertyBlock(_properties);
        }
    }
}
