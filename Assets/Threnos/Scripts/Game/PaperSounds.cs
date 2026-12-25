using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The paper of a fighter who folds a decoy: the decoy, trading places with it, the blades and the finisher.
    /// <see cref="FightSounds"/> plays what every fighter has, and leaves to this what it <see cref="Covers"/>.</summary>
    internal sealed class PaperSounds : MonoBehaviour
    {
        // The sounds were made for these times, in ticks.
        /// <summary>A blade is heard this long before it arrives.</summary>
        internal const int BladeLeadTicks = 4;

        /// <summary>The decoy's limb goes through the air this long before it hits.</summary>
        internal const int DecoySwingLeadTicks = 5;
        internal const int FallAfterBurstTicks = 8;

        private const float UnfoldVolume = 0.85f;
        private const float CrumpleVolume = 0.7f;
        // The next copy opens at nearly the same moment.
        private const float CopyCrumpleVolume = 0.45f;
        private const float CopyOpensVolume = 0.8f;
        private const float DecoySwingVolume = 0.6f;
        private const float DecoyHitVolume = 0.65f;
        private const float TearVolume = 0.65f;
        private const float BladeHitVolume = 0.8f;
        private const float StrikeVolume = 0.85f;
        private const float LastPalmVolume = 0.62f;

        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField, Tooltip("The decoy stands up.")] private AudioClip[] _unfold;
        [SerializeField, Tooltip("The decoy trembles before it moves.")] private AudioClip _warn;
        [SerializeField, Tooltip("The decoy meets a body.")] private AudioClip[] _copyHit;
        [SerializeField, Tooltip("The decoy or a copy falls into a ball.")] private AudioClip[] _crumple;
        [SerializeField, Tooltip("Somebody strikes through the decoy.")] private AudioClip[] _tear;
        [SerializeField, Tooltip("She and the decoy trade places.")] private AudioClip _swap;
        [SerializeField] private AudioClip _bladesFold;
        [SerializeField, Tooltip("A blade on its way.")] private AudioClip[] _bladeFly;
        [SerializeField, Tooltip("A blade meets a body.")] private AudioClip[] _bladeHit;
        [SerializeField, Tooltip("The finisher took hold, and she folds herself away.")] private AudioClip _gone;
        [SerializeField, Tooltip("A copy opens in the finisher. Also the decoy's limb in the air.")] private AudioClip[] _copyOpens;
        [SerializeField, Tooltip("Light to heavy: the copies of the finisher.")] private AudioClip[] _strikes;
        [SerializeField, Tooltip("In the silence of the finisher.")] private AudioClip _gather;
        [SerializeField, Tooltip("The end of the finisher.")] private AudioClip _lastPalm;
        [SerializeField, Tooltip("After the end of the finisher.")] private AudioClip _sheetsFall;

        private readonly SoundVersions _versions = new();

        internal static bool HasPaper(FighterData fighter) => fighter.Decoy != null;

        /// <summary>Whether a hit of this move is one of paper and not of a limb.</summary>
        internal static bool Covers(MoveData move) => move.Effect == MoveEffect.Blades;

        /// <summary>Whether the move sounds of paper instead of the whoosh of a limb.</summary>
        internal static bool CoversSwing(MoveData move) => move.Effect is MoveEffect.Fold or MoveEffect.Swap or MoveEffect.Blades;

        /// <summary>What can be heard on this frame of a side, whether it meets somebody or not.</summary>
        internal static PaperCue CueOf(FighterState side)
        {
            if (!HasPaper(side.Data)) return PaperCue.None;
            if (side.Action == FighterAction.Finisher) return CueOf(side.Data.Finisher, side.Frame);
            if (side.Action != FighterAction.Attack) return PaperCue.None;

            return side.Move.Effect switch
            {
                MoveEffect.Swap when side.Frame == 1 => PaperCue.Swap,
                MoveEffect.Blades when side.Frame == 1 => PaperCue.BladesFold,
                MoveEffect.Blades when SendsBlade(side.Move, side.Frame) => PaperCue.BladeFlies,
                _ => PaperCue.None,
            };
        }

        /// <summary>Whether the decoy of this side begins to tremble on this tick.</summary>
        internal static bool WarnsNow(FighterState side) =>
            HasPaper(side.Data) && side.Decoy.Warns && side.Decoy.Clock == side.Data.Decoy.Wait - side.Data.Decoy.Warning + 1;

        /// <summary>Whether the limb of the decoy is heard in the air from this tick on.</summary>
        internal static bool DecoySwingsNow(FighterState side) =>
            HasPaper(side.Data) && side.Decoy.IsStriking &&
            side.Decoy.StrikeFrame == Mathf.Max(1, side.Decoy.Copies.Frames.FirstActiveFrame - DecoySwingLeadTicks);

        private static bool SendsBlade(MoveData move, int frame)
        {
            var since = frame - (move.Frames.FirstActiveFrame - BladeLeadTicks);
            return since >= 0 && since % move.HitGap == 0 && since / move.HitGap < move.Hits;
        }

        private static PaperCue CueOf(FinisherData finisher, int frame)
        {
            if (frame == finisher.BurstFrame - PaperPath.LiftBeforeBurst) return PaperCue.SheetsGather;
            if (frame == finisher.BurstFrame + FallAfterBurstTicks) return PaperCue.SheetsFall;

            for (var i = 0; i < finisher.Strikes; i++)
            {
                var strike = finisher.FirstStrike + i * finisher.StrikeGap;
                if (frame == strike - PaperPath.CopyLead) return PaperCue.CopyOpens;
                if (frame == strike + PaperPath.CopyStays) return PaperCue.CopyCrumples;
            }

            return PaperCue.None;
        }

        /// <summary>Call once per tick.</summary>
        public void ShowTick(Fight fight)
        {
            if (fight.HasAdvanced)
            {
                ShowMotion(fight.Fighter);
                ShowMotion(fight.Opponent);
            }

            for (var i = 0; i < fight.Events.Count; i++) React(fight.Events[i]);
        }

        private void ShowMotion(FighterState side)
        {
            if (WarnsNow(side)) Play(_warn, 1f);
            if (DecoySwingsNow(side)) PlayNext(_copyOpens, DecoySwingVolume);

            switch (CueOf(side))
            {
                case PaperCue.Swap:
                    Play(_swap, 1f);
                    break;
                case PaperCue.BladesFold:
                    Play(_bladesFold, 1f);
                    break;
                case PaperCue.BladeFlies:
                    PlayNext(_bladeFly, 1f);
                    break;
                case PaperCue.CopyOpens:
                    PlayNext(_copyOpens, CopyOpensVolume);
                    break;
                case PaperCue.CopyCrumples:
                    PlayNext(_crumple, CopyCrumpleVolume);
                    break;
                case PaperCue.SheetsGather:
                    Play(_gather, 1f);
                    break;
                case PaperCue.SheetsFall:
                    Play(_sheetsFall, 1f);
                    break;
            }
        }

        private void React(in CombatEvent combatEvent)
        {
            if (!HasPaper(combatEvent.By.Data)) return;

            switch (combatEvent.Kind)
            {
                case CombatEventKind.DecoyFolded:
                    PlayNext(_unfold, UnfoldVolume);
                    break;
                case CombatEventKind.DecoyCrumpled:
                    PlayNext(_crumple, CrumpleVolume);
                    break;
                case CombatEventKind.DecoyTorn:
                    PlayNext(_tear, TearVolume);
                    break;
                case CombatEventKind.HitLanded when combatEvent.IsByDecoy:
                    PlayNext(_copyHit, DecoyHitVolume);
                    break;
                case CombatEventKind.HitLanded when Covers(combatEvent.Move):
                    PlayNext(_bladeHit, BladeHitVolume);
                    break;
                case CombatEventKind.FinisherStarted:
                    Play(_gone, 1f);
                    break;
                case CombatEventKind.FinisherStrike:
                    Play(_strikes[Mathf.Min(combatEvent.Index, _strikes.Length - 1)], StrikeVolume);
                    break;
                case CombatEventKind.FinisherBurst:
                    Play(_lastPalm, LastPalmVolume);
                    break;
            }
        }

        private void PlayNext(AudioClip[] versions, float volume) => Play(_versions.Next(versions), volume);

        private void Play(AudioClip clip, float volume) => _source.PlayOneShot(clip, volume * _volume);
    }
}
