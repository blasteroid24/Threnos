using System;
using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Lets the phone shake in the hand when a hard hit lands: longer and stronger through a combo, longest at a knockout.
    /// Light and guarded hits stay silent, or a fast fight would never stop buzzing. Android only. Unity's own call always buzzes for half a second, which is far too long for a hit.
    /// </summary>
    internal sealed class Vibration : IDisposable
    {
        public const int Levels = 8;

        /// <summary>Hits that freeze the fight for less than this do not reach the hand.</summary>
        private const int LightestHitStop = 6;
        private const int StrongestHitStop = 14;
        private const int ShortestMilliseconds = 12;
        private const int LongestMilliseconds = 55;
        private const int KnockoutMilliseconds = 160;
        private const int LeastAmplitude = 40;
        private const int MostAmplitude = 255;

        private readonly IBuzzer _buzzer;

        public Vibration() : this(CreateBuzzer())
        {
        }

        internal Vibration(IBuzzer buzzer)
        {
            _buzzer = buzzer;
            if (_buzzer == null) return;

            // Made ahead, so a hit allocates nothing.
            for (var level = 1; level <= Levels; level++)
            {
                var share = level / (float)Levels;
                var amplitude = Mathf.RoundToInt(Mathf.Lerp(LeastAmplitude, MostAmplitude, share));
                _buzzer.Prepare(level, Mathf.RoundToInt(Mathf.Lerp(ShortestMilliseconds, LongestMilliseconds, share)), amplitude);
                _buzzer.Prepare(Levels + level, KnockoutMilliseconds, amplitude);
            }
        }

        /// <summary>The player's own choice: 0 is off, 1 is all of it.</summary>
        public float Share { get; set; } = 1f;

        public void ShowTick(Fight fight)
        {
            if (_buzzer == null || Share <= 0f) return;

            var strongest = 0f;
            var isKnockout = false;
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var hit = fight.Events[i];
                if (hit.Kind is CombatEventKind.MoveStarted or CombatEventKind.SpecialRefused or CombatEventKind.HitBlocked or
                    CombatEventKind.HitStored or CombatEventKind.StoredHitLost)
                    continue;

                var freeze = hit.Kind == CombatEventKind.FinisherStrike ? hit.Move.Hit.HitStop : fight.HitStop;
                if (freeze < LightestHitStop) continue;

                strongest = Mathf.Max(strongest, Mathf.Min(1f, freeze / (float)StrongestHitStop));
                isKnockout |= hit.By.Opponent.Health == 0 && !hit.By.Opponent.IsDummy;
            }

            if (strongest <= 0f) return;

            var level = Mathf.Clamp(Mathf.CeilToInt(strongest * Share * Levels), 1, Levels);
            _buzzer.Play(isKnockout ? Levels + level : level);
        }

        public void Dispose() => _buzzer?.Dispose();

        private static IBuzzer CreateBuzzer()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return AndroidBuzzer.TryCreate(2 * Levels + 1);
#else
            return null;
#endif
        }
    }
}
