using UnityEngine;
using UnityEngine.SceneManagement;

namespace Threnos.Game
{
    /// <summary>Sounds while the game loads. It outlives the loading scene, to fade into the menu's music.</summary>
    internal sealed class LoadingSound : MonoBehaviour
    {
        private const float FadeInSeconds = 0.4f;
        private const float FadeOutSeconds = 1.2f;

        /// <summary>The frame that opens the arena is long, and would swallow the whole fade.</summary>
        private const float LongestStep = 0.05f;

        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.7f;

        private float _level;
        private bool _ends;

        private void Awake()
        {
            _source.volume = 0f;
            AudioListener.volume = SavedSettings.ShareOf(new SavedSettings().Sound);
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable() => SceneManager.sceneLoaded += EndWithLoading;

        private void OnDisable() => SceneManager.sceneLoaded -= EndWithLoading;

        private void Start() => _source.Play();

        private void Update()
        {
            var seconds = Mathf.Min(Time.unscaledDeltaTime, LongestStep);
            _level = Mathf.MoveTowards(_level, _ends ? 0f : 1f, seconds / (_ends ? FadeOutSeconds : FadeInSeconds));
            _source.volume = _volume * _level;
            if (_ends && _level == 0f) Destroy(gameObject);
        }

        private void EndWithLoading(Scene scene, LoadSceneMode mode)
        {
            // The fight's scene takes the place of the loading scene. The arena joins it, and comes last.
            if (mode == LoadSceneMode.Additive) _ends = true;
        }
    }
}
