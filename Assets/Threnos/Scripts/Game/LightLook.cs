using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>How one of the fight's lights shines in an arena. Where it shines from is the same everywhere.</summary>
    [Serializable]
    internal struct LightLook
    {
        [SerializeField] private Color _color;
        [SerializeField] private float _intensity;
        [SerializeField, Range(0f, 1f)] private float _shadowStrength;

        public LightLook(Color color, float intensity, float shadowStrength)
        {
            _color = color;
            _intensity = intensity;
            _shadowStrength = shadowStrength;
        }

        public Color Color => _color;

        public void ApplyTo(Light light)
        {
            light.color = _color;
            light.intensity = _intensity;
            light.shadowStrength = _shadowStrength;
        }
    }
}
