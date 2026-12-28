using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Sounds while the game loads, as loud as the player wants music. It outlives the loading scene, to fade into the menu's music.</summary>
    internal sealed class LoadingSound : MonoBehaviour
    {
        private const float FadeInSeconds = 0.4f;
        private const float FadeOutSeconds = 1.2f;

        /// <summary>The frame that opens the arena is long, and would swallow the whole fade.</summary>
        private const float LongestStep = 0.05f;

        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.7f;

        private float _level;
        private float _share;
        private bool _ends;

        /// <summary>Makes room for the menu's music, then takes itself away.</summary>
        public void FadeOut() => _ends = true;

        private void Awake()
        {
            _source.ignoreListenerVolume = true;
            _source.volume = 0f;
            var settings = new SavedSettings();
            _share = SavedSettings.ShareOf(settings.Music);
            AudioListener.volume = SavedSettings.ShareOf(settings.Sound);
            DontDestroyOnLoad(gameObject);
        }

        private void Start() => _source.Play();

        private void Update()
        {
            var seconds = Mathf.Min(Time.unscaledDeltaTime, LongestStep);
            _level = Mathf.MoveTowards(_level, _ends ? 0f : 1f, seconds / (_ends ? FadeOutSeconds : FadeInSeconds));
            _source.volume = _volume * _level * _share;
            if (_ends && _level == 0f) Destroy(gameObject);
        }
    }
}
