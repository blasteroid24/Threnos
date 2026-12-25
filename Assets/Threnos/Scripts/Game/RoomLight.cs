using System;
using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Darkens the room or arena behind the menu and during a finisher, slowly enough to never be a flash.</summary>
    internal sealed class RoomLight : MonoBehaviour
    {
        private const float DarkenPerTick = 1f / 24f;
        private const float BrightenPerTick = 1f / 40f;
        private const float LightInSky = 0.35f;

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
        private Renderer[] _everything = Array.Empty<Renderer>();
        private Light _light;
        private float _lightInArena;
        private bool _isInSky;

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

        /// <summary>
        /// A finisher that leaves the arena: nothing of it is drawn, and the fighters are dark against what is behind them. It changes
        /// at once, because the camera cuts there.
        /// </summary>
        public bool IsInSky
        {
            set
            {
                if (_isInSky == value) return;

                _isInSky = value;
                for (var i = 0; i < _everything.Length; i++)
                    if (_everything[i] != null) _everything[i].forceRenderingOff = value;
                if (_light != null) _light.intensity = _lightInArena * (value ? LightInSky : 1f);
            }
        }

        public void ResetTo()
        {
            IsInSky = false;
            Show(_rest);
        }

        /// <summary>Another arena stands around the fighters now.</summary>
        /// <param name="everything">All that has to go when a finisher leaves the arena.</param>
        /// <param name="light">The main light, already as bright as this arena wants it.</param>
        public void Surround(Renderer[] surfaces, Color background, Renderer[] everything, Light light)
        {
            IsInSky = false;
            _everything = everything;
            _light = light;
            _lightInArena = light.intensity;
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
