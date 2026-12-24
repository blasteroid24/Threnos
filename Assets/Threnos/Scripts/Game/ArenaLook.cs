using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// What an arena's scene brings to the fight besides its stones: light, shadow and sound. The light from all around
    /// and the reflections on the fighters come from the scene's own lighting settings.
    /// </summary>
    internal sealed class ArenaLook : MonoBehaviour
    {
        [SerializeField, Tooltip("Everything the finisher darkens. Their shaders need a _BaseColor.")]
        private Renderer[] _surfaces;
        [SerializeField, Tooltip("What shows where there is no surface.")] private Color _background;
        [SerializeField] private LightLook _mainLight;
        [SerializeField] private LightLook _edgeLight;
        [SerializeField] private LightLook _sideLight;
        [SerializeField, Tooltip("For the soft shadows at the feet.")] private Material _softShadow;
        [SerializeField, Tooltip("Optional. Goes round and round, quietly.")] private AudioClip _ambience;
        [SerializeField, Range(0f, 1f)] private float _ambienceVolume;
        [SerializeField, Tooltip("A foot on this floor, in a few versions.")] private AudioClip[] _steps;
        [SerializeField, Tooltip("A body on this floor, in a few versions.")] private AudioClip[] _falls;

        public Renderer[] Surfaces => _surfaces;
        public Color Background => _background;
        public LightLook MainLight => _mainLight;
        public LightLook EdgeLight => _edgeLight;
        public LightLook SideLight => _sideLight;
        public Material SoftShadow => _softShadow;
        public AudioClip Ambience => _ambience;
        public float AmbienceVolume => _ambienceVolume;
        public AudioClip[] Steps => _steps;
        public AudioClip[] Falls => _falls;
    }
}
