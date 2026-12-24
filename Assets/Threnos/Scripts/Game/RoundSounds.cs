using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The drums around the rounds of a match. The words belong to the announcer.</summary>
    internal sealed class RoundSounds : MonoBehaviour
    {
        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.64f;
        [SerializeField] private AudioClip _start;
        [SerializeField, Tooltip("Before the round that decides the match.")] private AudioClip _finalStart;
        [SerializeField] private AudioClip _timeOver;
        [SerializeField] private AudioClip _victory;
        [SerializeField] private AudioClip _defeat;

        /// <summary>Call once per tick of a match.</summary>
        public void ShowTick(Match match)
        {
            var clip = CueOf(match) switch
            {
                RoundCue.Start => _start,
                RoundCue.FinalStart => _finalStart,
                RoundCue.TimeOver => _timeOver,
                RoundCue.Victory => _victory,
                RoundCue.Defeat => _defeat,
                _ => null,
            };
            if (clip != null) _source.PlayOneShot(clip, _volume);
        }

        /// <summary>Ends what is still ringing, when the match is left or starts over.</summary>
        public void Hush() => _source.Stop();

        internal static RoundCue CueOf(Match match)
        {
            if (match.IsPractice) return RoundCue.None;

            return match.Phase switch
            {
                // The first round is made before the first tick, so nobody ever sees its tick 0.
                MatchPhase.Intro when match.PhaseTick == 1 => match.IsFinalRound ? RoundCue.FinalStart : RoundCue.Start,
                MatchPhase.RoundOver when match.PhaseTick == 0 && match.EndedByTime => RoundCue.TimeOver,
                MatchPhase.MatchOver when match.PhaseTick == 0 => match.Outcome switch
                {
                    MatchOutcome.FighterWins => RoundCue.Victory,
                    MatchOutcome.OpponentWins => RoundCue.Defeat,
                    _ => RoundCue.None,
                },
                _ => RoundCue.None,
            };
        }
    }
}
