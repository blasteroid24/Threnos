using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// What only one fighter sounds of. It sits on the fighter and comes and goes with them, so the fight knows none of them by name.
    /// <see cref="FightSounds"/> plays what every fighter has, and asks this what it has to leave out.
    /// </summary>
    internal abstract class FighterSounds : MonoBehaviour
    {
        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;

        [SerializeField, Tooltip("Under the gesture before the first round, all of them at once.")] private AudioClip[] _gesture;
        [SerializeField, Range(0f, 1f)] private float _gestureVolume = 0.7f;

        private readonly SoundVersions _versions = new();

        /// <summary>How loud the common hit is under a strike of the finisher.</summary>
        public virtual float HitUnderFinisher => FightSounds.UnderOwnFinisherVolume;

        /// <summary>The same for the end of the finisher. Most ends already have a blow in them.</summary>
        public virtual float HitUnderLastBlow => 0f;

        /// <summary>How much of the common weight comes under the end of the finisher.</summary>
        public virtual float WeightUnderLastBlow => FightSounds.UnderOwnSound;

        protected float Volume => _volume;

        /// <summary>Whether a hit of this move has a sound of its own, so that the common one stays under it.</summary>
        public abstract bool CoversHit(FighterState side, MoveData move);

        /// <summary>Whether the way to its hit has a sound of its own, instead of the whoosh of a limb.</summary>
        public virtual bool CoversSwing(FighterState side, MoveData move) => CoversHit(side, move);

        /// <summary>What is left of the common fall for somebody this fighter brought down, on the tick they meet the floor.</summary>
        public virtual FallVolumes UnderFall(FighterState fallen) => FallVolumes.Whole;

        /// <summary>Call once per tick.</summary>
        public abstract void ShowTick(Fight fight, FighterState side);

        /// <summary>Call on the tick on which <see cref="FighterView.GestureStrikes"/>.</summary>
        public void PlayGesture()
        {
            foreach (var clip in _gesture) Play(clip, _gestureVolume);
        }

        /// <summary>Ends what must not ring into the next round.</summary>
        public virtual void BeginRound()
        {
        }

        /// <summary>Ends whatever is still ringing.</summary>
        public virtual void Hush() => _source.Stop();

        protected static AudioClip StepAt(AudioClip[] steps, int index) => steps[Mathf.Min(index, steps.Length - 1)];

        protected void PlayNext(AudioClip[] versions, float volume) => Play(_versions.Next(versions), volume);

        protected void Play(AudioClip clip, float volume) => _source.PlayOneShot(clip, volume * _volume);
    }
}
