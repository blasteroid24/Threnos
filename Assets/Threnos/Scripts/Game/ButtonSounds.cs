using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The sounds of the buttons on the screens around the fight.</summary>
    internal sealed class ButtonSounds : MonoBehaviour
    {
        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.44f;
        [SerializeField, Tooltip("To the next choice, or one step of a setting.")] private AudioClip _move;
        [SerializeField, Tooltip("Opens something.")] private AudioClip _confirm;
        [SerializeField] private AudioClip _back;
        [SerializeField, Tooltip("Into a fight.")] private AudioClip _fight;

        // A pause stops every other sound, but its buttons still answer.
        private void Awake() => _source.ignoreListenerPause = true;

        public void Move() => Play(_move);
        public void Confirm() => Play(_confirm);
        public void Back() => Play(_back);
        public void StartFight() => Play(_fight);

        private void Play(AudioClip clip) => _source.PlayOneShot(clip, _volume);
    }
}
