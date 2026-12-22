using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Plays a sound for each thing combat reports.</summary>
    internal sealed class FightSounds : MonoBehaviour
    {
        private const int MediumHitStop = 5;
        private const int HeavyHitStop = 8;
        private const int WhooshLeadTicks = 3;

        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField] private AudioClip _whooshLight;
        [SerializeField] private AudioClip _whooshHeavy;
        [SerializeField] private AudioClip _hitLight;
        [SerializeField] private AudioClip _hitMedium;
        [SerializeField] private AudioClip _hitHeavy;
        [SerializeField] private AudioClip _refused;
        [SerializeField] private AudioClip _snap;
        [SerializeField] private AudioClip _needle;
        [SerializeField] private AudioClip _deepBell;
        [SerializeField, Tooltip("Five notes, low to high.")] private AudioClip[] _notes;

        public void ShowTick(TrainingFight fight)
        {
            var fighter = fight.Fighter;
            if (fighter.Action == FighterAction.Attack && fight.HitStop == 0 &&
                fighter.Move.Effect != MoveEffect.Detonate &&
                fighter.Frame == fighter.Move.Frames.FirstActiveFrame - WhooshLeadTicks)
                Play(fighter.Move.Hit.HitStop >= HeavyHitStop ? _whooshHeavy : _whooshLight, 0.55f);

            for (var i = 0; i < fight.Events.Count; i++) React(fight.Events[i]);
        }

        private void React(in CombatEvent combatEvent)
        {
            switch (combatEvent.Kind)
            {
                case CombatEventKind.HitLanded:
                    PlayHit(combatEvent.Move);
                    break;
                case CombatEventKind.SpecialRefused:
                    Play(_refused, 0.6f);
                    break;
                case CombatEventKind.MarkBurst:
                    PlayNote(combatEvent.Index);
                    break;
                case CombatEventKind.FinisherStarted:
                    Play(_hitHeavy, 1f);
                    break;
                case CombatEventKind.FinisherStrike:
                    Play(_hitMedium, 0.8f);
                    PlayNote(combatEvent.Index);
                    break;
                case CombatEventKind.FinisherBurst:
                    Play(_hitHeavy, 1f);
                    Play(_deepBell, 1f);
                    break;
            }
        }

        private void PlayHit(MoveData move)
        {
            if (move.Effect == MoveEffect.Detonate)
            {
                Play(_snap, 1f);
                return;
            }

            if (move.Effect == MoveEffect.PassThrough) Play(_needle, 0.8f);

            var hitStop = move.Hit.HitStop;
            Play(hitStop >= HeavyHitStop ? _hitHeavy : hitStop >= MediumHitStop ? _hitMedium : _hitLight, 1f);
        }

        private void PlayNote(int index) => Play(_notes[Mathf.Min(index, _notes.Length - 1)], 0.7f);

        private void Play(AudioClip clip, float volume) => _source.PlayOneShot(clip, volume * _volume);
    }
}
