using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Darkens the white room during a finisher, slowly enough to never be a flash.</summary>
    internal sealed class RoomLight : MonoBehaviour
    {
        private const float DarkenPerTick = 1f / 24f;
        private const float BrightenPerTick = 1f / 40f;

        [SerializeField] private Camera _camera;
        [SerializeField] private Renderer _floor;
        [SerializeField] private Color _bright = Color.white;
        [SerializeField] private Color _dark = new Color(0.075f, 0.05f, 0.09f);

        private MaterialPropertyBlock _properties;
        private int _colorId;
        private float _darkness;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _colorId = Shader.PropertyToID("_BaseColor");
        }

        public void ResetTo() => Show(0f);

        public void ShowTick(TrainingFight fight)
        {
            var fighter = fight.Fighter;
            var dark = fighter.Action == FighterAction.Finisher && fighter.Frame < fighter.Data.Finisher.BurstFrame;
            var darkness = dark
                ? Mathf.Min(1f, _darkness + DarkenPerTick)
                : Mathf.Max(0f, _darkness - BrightenPerTick);
            if (darkness != _darkness) Show(darkness);
        }

        private void Show(float darkness)
        {
            _darkness = darkness;
            var color = Color.Lerp(_bright, _dark, Mathf.SmoothStep(0f, 1f, darkness));
            _camera.backgroundColor = color;
            RenderSettings.fogColor = color;
            _properties.SetColor(_colorId, color);
            _floor.SetPropertyBlock(_properties);
        }
    }
}
