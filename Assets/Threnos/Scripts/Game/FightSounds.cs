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

        /// <summary>A hit with a longer freeze than this gets a deep thud under it, louder and louder up to the last one.</summary>
        private const int ThudFromHitStop = 4;
        private const int LoudestThudHitStop = 14;
        private const float DashVolume = 0.45f;

        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField] private AudioClip[] _whooshLight;
        [SerializeField] private AudioClip[] _whooshHeavy;
        [SerializeField] private AudioClip[] _dash;
        [SerializeField] private AudioClip[] _punchLight;
        [SerializeField] private AudioClip[] _punchHeavy;
        [SerializeField] private AudioClip[] _kickLight;
        [SerializeField] private AudioClip[] _kickHeavy;
        [SerializeField, Tooltip("A strike that meets the guard.")] private AudioClip[] _block;
        [SerializeField, Tooltip("The weight under a hard hit.")] private AudioClip[] _thud;
        [SerializeField, Tooltip("Under the hit that ends a round.")] private AudioClip _toll;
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

        public void ShowTick(Fight fight)
        {
            PlayMotion(fight, fight.Fighter);
            PlayMotion(fight, fight.Opponent);
            for (var i = 0; i < fight.Events.Count; i++) React(fight, fight.Events[i]);
        }

        /// <summary>Call once per tick of a match.</summary>
        public void Announce(Match match)
        {
            if (match.IsPractice) return;
            if (match.Phase == MatchPhase.Fighting && match.PhaseTick == 0) Play(_fight, 1f);
            if (match.Phase == MatchPhase.RoundOver && !match.EndedByTime && match.PhaseTick == KnockoutWordTick)
                Play(_knockout, 1f);
        }

        /// <summary>Ends what is still ringing, when the fight is left or starts over.</summary>
        public void Hush() => _source.Stop();

        private void PlayMotion(Fight fight, FighterState side)
        {
            if (!fight.HasAdvanced) return;

            if (fight.HitStop == 0 && side.Action == FighterAction.Attack) PlaySwing(side.Move, side.Frame);
            if (side.Action == FighterAction.Finisher &&
                FinisherPath.DashStartingAt(side.Data.Finisher, side.Frame) >= 0)
                PlayNext(_dash, 0.8f);
            if (side.Action is FighterAction.DashForward or FighterAction.DashBack && side.Frame == 1)
                PlayNext(_dash, DashVolume);
            if (side.Action == FighterAction.Down && side.Frame == FallPath.LandTickOf(side))
            {
                PlayNext(_kickLight, 0.6f);
                PlayNext(_thud, 0.7f);
            }
        }

        private void PlaySwing(MoveData move, int frame)
        {
            if (move.Effect == MoveEffect.Detonate) return;

            var heavy = move.Hit.HitStop >= HeavyHitStop;
            var hitsIn = move.Frames.FirstActiveFrame - (heavy ? HeavyWhooshLeadTicks : LightWhooshLeadTicks);
            var isNextHit = move.Hits > 1 && frame > hitsIn && (frame - hitsIn) % move.HitGap == 0 &&
                (frame - hitsIn) / move.HitGap < move.Hits;
            if (frame != hitsIn && !isNextHit) return;

            PlayNext(move.Effect == MoveEffect.PassThrough ? _dash : heavy ? _whooshHeavy : _whooshLight, 0.7f);
        }

        private void React(Fight fight, in CombatEvent combatEvent)
        {
            switch (combatEvent.Kind)
            {
                case CombatEventKind.HitLanded:
                    PlayHit(combatEvent.Move);
                    PlayWeight(fight, combatEvent.By.Opponent);
                    break;
                case CombatEventKind.HitBlocked:
                    PlayNext(_block, combatEvent.Move.Hit.HitStop >= HardHitStop ? 1f : 0.75f);
                    break;
                // Only the player needs to hear that a press did nothing.
                case CombatEventKind.SpecialRefused when combatEvent.By == fight.Fighter:
                    Play(_refused, 0.6f);
                    break;
                case CombatEventKind.MarkBurst:
                    Play(StepAt(_bursts, combatEvent.Index), 1f);
                    if (combatEvent.By.Opponent.Health == 0) PlayWeight(fight, combatEvent.By.Opponent);
                    break;
                case CombatEventKind.FinisherStarted:
                    PlayNext(_kickHeavy, 0.8f);
                    Play(_lightsOut, 0.6f);
                    break;
                case CombatEventKind.FinisherStrike:
                    // The last strikes, the knee and the palms, have the whole body behind them.
                    PlayNext(
                        combatEvent.Index >= combatEvent.By.Data.Finisher.Strikes - WholeBodyStrikes ? _kickHeavy : _punchHeavy, 0.8f);
                    Play(StepAt(_strikes, combatEvent.Index), 0.9f);
                    break;
                case CombatEventKind.FinisherBurst:
                    PlayNext(_kickHeavy, 0.8f);
                    Play(_finalBlow, 1f);
                    PlayWeight(fight, combatEvent.By.Opponent);
                    break;
            }
        }

        private void PlayWeight(Fight fight, FighterState target)
        {
            var weight = Mathf.InverseLerp(ThudFromHitStop, LoudestThudHitStop, fight.HitStop);
            if (weight > 0f) PlayNext(_thud, weight);
            if (target.Health == 0 && !target.IsDummy) Play(_toll, 1f);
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
            if (IsKick(move)) PlayNext(hard ? _kickHeavy : _kickLight, 1f);
            else PlayNext(hard ? _punchHeavy : _punchLight, 1f);
        }

        private static bool IsKick(MoveData move) => PlaceholderPoses.StrikeFor(move.Id).Limb is
            StrikeLimb.LeftFoot or StrikeLimb.RightFoot or StrikeLimb.RightKnee;

        private static AudioClip StepAt(AudioClip[] steps, int index) => steps[Mathf.Min(index, steps.Length - 1)];

        private void PlayNext(AudioClip[] versions, float volume)
        {
            _turn = (_turn + 1) % versions.Length;
            Play(versions[_turn], volume);
        }

        private void Play(AudioClip clip, float volume) => _source.PlayOneShot(clip, volume * _volume);
    }
}
