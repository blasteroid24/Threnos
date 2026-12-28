using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The marks of a fighter who leaves them on others: the needle, the snap that sets them off, and how they burst.</summary>
    internal sealed class MarkSounds : FighterSounds
    {
        internal const float LastBlowVolume = 0.9f;
        internal const float HitUnderLastBlowVolume = 0.25f;

        // The strikes of the finisher are those of a body, with their own sound on top.
        private const float FinisherHitVolume = 0.5f;
        private const float StrikeVolume = 0.9f;

        [SerializeField] private AudioClip _needle;
        [SerializeField] private AudioClip _snap;
        [SerializeField, Tooltip("Low to high: marks bursting.")] private AudioClip[] _bursts;
        [SerializeField, Tooltip("Low to high: the finisher's strikes.")] private AudioClip[] _strikes;
        [SerializeField, Tooltip("The end of the finisher.")] private AudioClip _finalBlow;

        public override float HitUnderFinisher => FinisherHitVolume;

        public override float HitUnderLastBlow => HitUnderLastBlowVolume;

        public override float WeightUnderLastBlow => 1f;

        public override bool CoversHit(FighterState side, MoveData move) => false;

        public override void ShowTick(Fight fight, FighterState side)
        {
            for (var i = 0; i < fight.Events.Count; i++)
                if (fight.Events[i].By == side) React(fight.Events[i]);
        }

        private void React(in CombatEvent combatEvent)
        {
            switch (combatEvent.Kind)
            {
                case CombatEventKind.HitLanded when combatEvent.Move.Effect == MoveEffect.Detonate:
                    Play(_snap, 1f);
                    break;
                case CombatEventKind.HitLanded when combatEvent.Move.Effect == MoveEffect.PassThrough:
                    Play(_needle, 1f);
                    break;
                case CombatEventKind.MarkBurst:
                    Play(StepAt(_bursts, combatEvent.Index), 1f);
                    break;
                case CombatEventKind.FinisherStrike:
                    Play(StepAt(_strikes, combatEvent.Index), StrikeVolume);
                    break;
                case CombatEventKind.FinisherBurst:
                    Play(_finalBlow, LastBlowVolume);
                    break;
            }
        }
    }
}
