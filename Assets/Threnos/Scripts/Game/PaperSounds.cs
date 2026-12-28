using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The paper of a fighter who throws paper bombs: the bomb, the blades and the finisher.
    /// <see cref="FightSounds"/> plays what every fighter has, and leaves to this what it <see cref="Covers"/>.</summary>
    internal sealed class PaperSounds : MonoBehaviour
    {
        // The sounds were made for these times, in ticks.
        /// <summary>A blade is heard this long before it arrives.</summary>
        internal const int BladeLeadTicks = 4;

        /// <summary>The bomb begins to fold on this frame of the throw.</summary>
        internal const int BombFoldsFrame = 2;
        internal const int CopiesOpenFrame = 4;

        private const float LandVolume = 0.5f;
        private const float LostVolume = 0.6f;
        private const float SwellVolume = 0.8f;
        private const float CrashVolume = 0.7f;
        private const float WrapVolume = 0.75f;
        private const float BladeHitVolume = 0.8f;
        private const float StrikeVolume = 0.85f;
        internal const float GreatBurstVolume = 0.8f;

        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField, Tooltip("Sheets fold to a bomb in her hand.")] private AudioClip _bombFold;
        [SerializeField, Tooltip("The bomb leaves her hand.")] private AudioClip _bombThrow;
        [SerializeField, Tooltip("It holds on to somebody, or comes to lie.")] private AudioClip[] _bombStick;
        [SerializeField, Tooltip("It swells, tighter each time.")] private AudioClip[] _bombSwell;
        [SerializeField, Tooltip("She pulls it open.")] private AudioClip _bombPull;
        [SerializeField] private AudioClip _bombBurst;
        [SerializeField, Tooltip("It falls apart and nothing happens.")] private AudioClip _bombLost;
        [SerializeField] private AudioClip _bladesFold;
        [SerializeField, Tooltip("A blade on its way.")] private AudioClip[] _bladeFly;
        [SerializeField, Tooltip("A blade meets a body.")] private AudioClip[] _bladeHit;
        [SerializeField, Tooltip("The finisher took hold, and she folds herself away.")] private AudioClip _gone;
        [SerializeField, Tooltip("Five copies open around the target.")] private AudioClip _copiesOpen;
        [SerializeField, Tooltip("Light to heavy: the copies of the finisher.")] private AudioClip[] _strikes;
        [SerializeField, Tooltip("The sheets of a copy fly onto the target.")] private AudioClip[] _wrap;
        [SerializeField, Tooltip("The wrapping closes to one packet.")] private AudioClip _packetCloses;
        [SerializeField, Tooltip("The packet cracks, wider each time.")] private AudioClip[] _packetCracks;
        [SerializeField, Tooltip("The end of the finisher.")] private AudioClip _packetBursts;
        [SerializeField, Tooltip("The target comes down, and the paper after it.")] private AudioClip _crash;

        private readonly SoundVersions _versions = new();
        private int _swellsOfFighter;
        private int _swellsOfOpponent;

        internal static bool HasPaper(FighterData fighter) => fighter.Bomb != null;

        /// <summary>Whether a hit of this move is one of paper and not of a limb.</summary>
        internal static bool Covers(MoveData move) => move.Effect is MoveEffect.Blades or MoveEffect.Burst;

        /// <summary>Whether the move sounds of paper instead of the whoosh of a limb.</summary>
        internal static bool CoversSwing(MoveData move) => move.Effect is MoveEffect.Toss or MoveEffect.Burst or MoveEffect.Blades;

        /// <summary>What can be heard on this frame of a side, whether it meets somebody or not.</summary>
        internal static PaperCue CueOf(FighterState side)
        {
            if (!HasPaper(side.Data)) return PaperCue.None;
            if (side.Action == FighterAction.Finisher) return CueOf(side.Data.Finisher, side.Frame);
            if (side.Action != FighterAction.Attack) return PaperCue.None;

            return side.Move.Effect switch
            {
                MoveEffect.Toss when side.JustReached(BombFoldsFrame) => PaperCue.BombFolds,
                MoveEffect.Burst when side.JustReached(1) => PaperCue.BombPulled,
                MoveEffect.Blades when side.JustReached(1) => PaperCue.BladesFold,
                MoveEffect.Blades when SendsBlade(side) => PaperCue.BladeFlies,
                _ => PaperCue.None,
            };
        }

        private static bool SendsBlade(FighterState side)
        {
            var move = side.Move;
            for (var i = 0; i < move.Hits; i++)
                if (side.JustReached(move.Frames.FirstActiveFrame - BladeLeadTicks + i * move.HitGap)) return true;
            return false;
        }

        private static PaperCue CueOf(FinisherData finisher, int frame)
        {
            if (frame == CopiesOpenFrame) return PaperCue.CopiesOpen;
            if (frame == finisher.BurstFrame - PaperPath.ClosesFrom) return PaperCue.PacketCloses;
            if (frame == finisher.BurstFrame + FallPath.LandTick) return PaperCue.TargetCrashes;
            if (CrackAt(finisher, frame) >= 0) return PaperCue.PacketCracks;

            for (var i = 0; i < finisher.Strikes; i++)
                if (frame == finisher.FirstStrike + i * finisher.StrikeGap + PaperPath.CopyStays) return PaperCue.SheetsWrap;
            return PaperCue.None;
        }

        /// <returns>Which crack of the packet falls on this frame, or -1.</returns>
        private static int CrackAt(FinisherData finisher, int frame)
        {
            for (var i = 0; i < PaperPath.CrackCount; i++)
                if (frame == PaperPath.CrackFrame(finisher, i)) return i;
            return -1;
        }

        /// <summary>Call once per tick.</summary>
        public void ShowTick(Fight fight)
        {
            if (fight.HasNewFrames)
            {
                ShowMotion(fight.Fighter, ref _swellsOfFighter);
                ShowMotion(fight.Opponent, ref _swellsOfOpponent);
            }

            for (var i = 0; i < fight.Events.Count; i++) React(fight.Events[i]);
        }

        private void ShowMotion(FighterState side, ref int swells)
        {
            if (!HasPaper(side.Data)) return;

            var now = PaperPath.SwellsOf(side.Bomb, side.Data.Bomb);
            if (now > swells) Play(_bombSwell[Mathf.Min(now, _bombSwell.Length) - 1], SwellVolume);
            swells = now;

            switch (CueOf(side))
            {
                case PaperCue.BombFolds:
                    Play(_bombFold, 1f);
                    break;
                case PaperCue.BombPulled:
                    Play(_bombPull, 1f);
                    break;
                case PaperCue.BladesFold:
                    Play(_bladesFold, 1f);
                    break;
                case PaperCue.BladeFlies:
                    PlayNext(_bladeFly, 1f);
                    break;
                case PaperCue.CopiesOpen:
                    Play(_copiesOpen, 1f);
                    break;
                case PaperCue.SheetsWrap:
                    PlayNext(_wrap, WrapVolume);
                    break;
                case PaperCue.PacketCloses:
                    Play(_packetCloses, 1f);
                    break;
                case PaperCue.PacketCracks:
                    Play(_packetCracks[Mathf.Min(CrackAt(side.Data.Finisher, side.Frame), _packetCracks.Length - 1)], 1f);
                    break;
                case PaperCue.TargetCrashes:
                    Play(_crash, CrashVolume);
                    break;
            }
        }

        private void React(in CombatEvent combatEvent)
        {
            if (!HasPaper(combatEvent.By.Data)) return;

            switch (combatEvent.Kind)
            {
                case CombatEventKind.BombThrown:
                    Play(_bombThrow, 1f);
                    break;
                case CombatEventKind.BombStuck:
                    PlayNext(_bombStick, 1f);
                    break;
                case CombatEventKind.BombLanded:
                    PlayNext(_bombStick, LandVolume);
                    break;
                case CombatEventKind.BombBurst:
                    Play(_bombBurst, 1f);
                    break;
                case CombatEventKind.BombLost:
                    Play(_bombLost, LostVolume);
                    break;
                case CombatEventKind.HitLanded when combatEvent.Move.Effect == MoveEffect.Blades:
                    PlayNext(_bladeHit, BladeHitVolume);
                    break;
                case CombatEventKind.FinisherStarted:
                    Play(_gone, 1f);
                    break;
                case CombatEventKind.FinisherStrike:
                    Play(_strikes[Mathf.Min(combatEvent.Index, _strikes.Length - 1)], StrikeVolume);
                    break;
                case CombatEventKind.FinisherBurst:
                    Play(_packetBursts, GreatBurstVolume);
                    break;
            }
        }

        private void PlayNext(AudioClip[] versions, float volume) => Play(_versions.Next(versions), volume);

        private void Play(AudioClip clip, float volume) => _source.PlayOneShot(clip, volume * _volume);
    }
}
