using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The sound of the place itself, under everything else. It never starts or ends with a cut.</summary>
    internal sealed class ArenaSound : MonoBehaviour
    {
        private const float FadeInSeconds = 1.5f;
        private const float FadeOutSeconds = 0.2f;

        [SerializeField] private AudioSource _source;

        private float _volume;
        private float _level;
        private bool _ends = true;

        public bool IsHeard => _level > 0f;

        /// <param name="clip">Null for an arena without a sound of its own.</param>
        public void Begin(AudioClip clip, float volume)
        {
            _source.clip = clip;
            _source.volume = 0f;
            _volume = volume;
            _level = 0f;
            _ends = clip == null;
            if (clip != null) _source.Play();
        }

        public void FadeOut() => _ends = true;

        /// <summary>Lets go of the clip, so it can leave the memory together with its arena.</summary>
        public void Forget() => Begin(null, 0f);

        private void Update()
        {
            var wanted = _ends ? 0f : 1f;
            if (_level == wanted) return;

            _level = Mathf.MoveTowards(
                _level, wanted, Time.unscaledDeltaTime / (_ends ? FadeOutSeconds : FadeInSeconds));
            _source.volume = _volume * _level;
        }
    }
}
