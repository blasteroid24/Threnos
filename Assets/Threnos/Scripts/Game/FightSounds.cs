using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Plays a sound for each thing combat reports. Sounds heard often have a few versions, used in turn,
    /// so a combo never sounds copied.</summary>
    internal sealed class FightSounds : MonoBehaviour
    {
        private const int HardHitStop = 6;
        private const int HeavyHitStop = 8;
        private const int WholeBodyStrikes = 2;
        /// <summary>Lets the last hit be heard before the announcer speaks.</summary>
        private const int KnockoutWordTick = 12;
        // The loudest part of a whoosh is in its middle, and should meet the hit.
        private const int LightWhooshLeadTicks = 6;
        private const int HeavyWhooshLeadTicks = 10;

        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField] private AudioClip[] _whooshLight;
        [SerializeField] private AudioClip[] _whooshHeavy;
        [SerializeField] private AudioClip[] _dash;
        [SerializeField] private AudioClip[] _punchLight;
        [SerializeField] private AudioClip[] _punchHeavy;
        [SerializeField] private AudioClip[] _kickLight;
        [SerializeField] private AudioClip[] _kickHeavy;
        [SerializeField] private AudioClip _refused;
        [SerializeField] private AudioClip _lightsOut;
        [SerializeField] private AudioClip _needle;
        [SerializeField] private AudioClip _snap;
        [SerializeField, Tooltip("Low to high: marks bursting.")] private AudioClip[] _bursts;
        [SerializeField, Tooltip("Low to high: the finisher's strikes.")] private AudioClip[] _strikes;
        [SerializeField, Tooltip("The end of the finisher.")] private AudioClip _finalBlow;
        [SerializeField, Tooltip("The announcer. Only for a match.")] private AudioClip _fight;
        [SerializeField, Tooltip("The announcer. Only for a match.")] private AudioClip _knockout;

        private int _turn;

        public void ShowTick(TrainingFight fight)
        {
            var fighter = fight.Fighter;
            if (fight.HitStop == 0 && fighter.Action == FighterAction.Attack) PlaySwing(fighter.Move, fighter.Frame);
            if (fighter.Action == FighterAction.Finisher &&
                FinisherPath.DashStartingAt(fighter.Data.Finisher, fighter.Frame) >= 0)
                PlayNext(_dash, 0.8f);

            for (var i = 0; i < fight.Events.Count; i++) React(fight.Fighter.Data.Finisher, fight.Events[i]);
        }

        /// <summary>Call once per tick of a match.</summary>
        public void Announce(Match match)
        {
            if (match.Phase == MatchPhase.Fighting && match.PhaseTick == 0) Play(_fight, 1f);
            if (match.Phase == MatchPhase.RoundOver && !match.EndedByTime && match.PhaseTick == KnockoutWordTick)
                Play(_knockout, 1f);
        }

        private void PlaySwing(MoveData move, int frame)
        {
            if (move.Effect == MoveEffect.Detonate) return;

            var heavy = move.Hit.HitStop >= HeavyHitStop;
            if (frame != move.Frames.FirstActiveFrame - (heavy ? HeavyWhooshLeadTicks : LightWhooshLeadTicks)) return;

            PlayNext(move.Effect == MoveEffect.PassThrough ? _dash : heavy ? _whooshHeavy : _whooshLight, 0.7f);
        }

        private void React(FinisherData finisher, in CombatEvent combatEvent)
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
                    Play(StepAt(_bursts, combatEvent.Index), 1f);
                    break;
                case CombatEventKind.FinisherStarted:
                    PlayNext(_kickHeavy, 0.8f);
                    Play(_lightsOut, 0.6f);
                    break;
                case CombatEventKind.FinisherStrike:
                    // The last strikes, the knee and the palms, have the whole body behind them.
                    PlayNext(
                        combatEvent.Index >= finisher.Strikes - WholeBodyStrikes ? _kickHeavy : _punchHeavy, 0.8f);
                    Play(StepAt(_strikes, combatEvent.Index), 0.9f);
                    break;
                case CombatEventKind.FinisherBurst:
                    PlayNext(_kickHeavy, 0.8f);
                    Play(_finalBlow, 1f);
                    break;
            }
        }

        private void PlayHit(MoveData move)
        {
            if (move.Effect == MoveEffect.Detonate)
            {
                PlayNext(_punchLight, 0.8f);
                Play(_snap, 1f);
                return;
            }

            if (move.Effect == MoveEffect.PassThrough) Play(_needle, 1f);

            var hard = move.Hit.HitStop >= HardHitStop;
            // The heavy button is the kicks and the knee.
            if (move.Button == FighterButtons.Heavy) PlayNext(hard ? _kickHeavy : _kickLight, 1f);
            else PlayNext(hard ? _punchHeavy : _punchLight, 1f);
        }

        private static AudioClip StepAt(AudioClip[] steps, int index) => steps[Mathf.Min(index, steps.Length - 1)];

        private void PlayNext(AudioClip[] versions, float volume)
        {
            _turn = (_turn + 1) % versions.Length;
            Play(versions[_turn], volume);
        }

        private void Play(AudioClip clip, float volume) => _source.PlayOneShot(clip, volume * _volume);
    }
}
