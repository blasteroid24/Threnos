using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Darkens the room or arena behind the menu and during a finisher, slowly enough to never be a flash.</summary>
    internal sealed class RoomLight : MonoBehaviour
    {
        private const float DarkenPerTick = 1f / 24f;
        private const float BrightenPerTick = 1f / 40f;

        [SerializeField] private Camera _camera;
        [SerializeField, Tooltip("Everything around the fighters. Their shaders need a _BaseColor. An arena brings its own.")]
        private Renderer[] _surfaces;
        [SerializeField, Tooltip("The color multiplied into the surfaces while nothing is dark.")]
        private Color _bright = Color.white;
        [SerializeField, Tooltip("What shows where there is no surface.")]
        private Color _background = Color.white;
        [SerializeField] private Color _dark = new Color(0.075f, 0.05f, 0.09f);

        [SerializeField, Range(0f, 1f), Tooltip("How dark it is behind the menu, so the fighter and the words stand out.")]
        private float _menuDarkness = 0.45f;

        private MaterialPropertyBlock _properties;
        private int _colorId;
        private float _darkness;
        private float _rest;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _colorId = Shader.PropertyToID("_BaseColor");
        }

        /// <summary>Whether this is the arena behind the menu. Without <see cref="ResetTo"/> it changes slowly.</summary>
        public bool IsBehindMenu
        {
            set => _rest = value ? _menuDarkness : 0f;
        }

        public void ResetTo() => Show(_rest);

        /// <summary>Another arena stands around the fighters now.</summary>
        public void Surround(Renderer[] surfaces, Color background)
        {
            _surfaces = surfaces;
            _background = background;
            Show(_darkness);
        }

        public void ShowTick(Fight fight)
        {
            var dark = IsDarkFor(fight.Fighter) || IsDarkFor(fight.Opponent);
            if (dark) MoveTo(1f, DarkenPerTick);
            else Rest();
        }

        /// <summary>One tick on the way back to how the arena is when nothing darkens it.</summary>
        public void Rest() => MoveTo(_rest, BrightenPerTick);

        private void MoveTo(float darkness, float most)
        {
            var next = Mathf.MoveTowards(_darkness, darkness, most);
            if (next != _darkness) Show(next);
        }

        private static bool IsDarkFor(FighterState side) =>
            side.Action == FighterAction.Finisher && side.Frame < side.Data.Finisher.BurstFrame;

        private void Show(float darkness)
        {
            _darkness = darkness;
            var amount = Mathf.SmoothStep(0f, 1f, darkness);
            var background = Color.Lerp(_background, _dark, amount);
            _camera.backgroundColor = background;
            RenderSettings.fogColor = background;
            _properties.SetColor(_colorId, Color.Lerp(_bright, _dark, amount));
            for (var i = 0; i < _surfaces.Length; i++) _surfaces[i].SetPropertyBlock(_properties);
        }
    }
}
