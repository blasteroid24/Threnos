using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The music of the title and the menu. It fades instead of stopping, and goes on where it was.</summary>
    internal sealed class ScreenMusic : MonoBehaviour
    {
        private const float FadeSeconds = 1.2f;

        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.35f;

        private float _level;
        private bool _plays;

        public bool IsWanted { get; set; }

        /// <summary>Whether any of it can be heard.</summary>
        public bool IsHeard => _level > 0f;

        private void Awake() => _source.volume = 0f;

        /// <summary>Call once per rendered frame.</summary>
        public void Advance(float seconds)
        {
            var wanted = IsWanted ? 1f : 0f;
            if (_level == wanted) return;

            _level = Mathf.MoveTowards(_level, wanted, seconds / FadeSeconds);
            _source.volume = _volume * _level;
            if (_plays == IsHeard) return;

            _plays = IsHeard;
            if (_plays) _source.Play();
            else _source.Pause();
        }
    }
}
