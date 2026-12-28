using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The iron plates and the electricity of a fighter who strikes with magnets. <see cref="FightSounds"/> plays
    /// what every fighter has, and leaves the moves to this that <see cref="Covers"/>.</summary>
    internal sealed class MagnetSounds : MonoBehaviour
    {
        /// <summary>The sounds were made for these: the plates arrive this long after they left.</summary>
        internal const int PlatesOutTicks = 11;

        /// <summary>They clamp to her this long after the sound of their way back starts.</summary>
        internal const int PlatesHomeTicks = 10;

        /// <summary>Recall turns at once: the last plate is home this long after the first active frame.</summary>
        internal const int RecallHomeTicks = 16;

        /// <summary>They are home this long before she can act again.</summary>
        internal const int HomeBeforeEnd = 4;
        internal const int FinisherHomeBeforeEnd = 10;

        /// <summary>The rails load this long before they shoot.</summary>
        internal const int DrawInTicks = 12;

        /// <summary>The plates are nearest this long after their sound starts, when the strike lands.</summary>
        internal const int CircleLeadTicks = 12;

        // On every hit there is. It must not tire anybody.
        private const float SparkVolume = 0.7f;
        private const float BlockedVolume = 0.4f;
        private const float PlateHitVolume = 0.7f;
        private const float ShotShockVolume = 0.6f;
        private const float CircleVolume = 0.85f;
        internal const float StrikeVolume = 0.9f;

        // The common fall and blow sound at the same moment, and all of it together must not clip.
        internal const float LightningVolume = 0.85f;
        internal const float SlammedVolume = 0.4f;
        private const float FellVolume = 0.25f;

        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField, Tooltip("On top of every hit.")] private AudioClip[] _spark;
        [SerializeField, Tooltip("The plates fly out.")] private AudioClip _leave;
        [SerializeField, Tooltip("They fly back and clamp to her.")] private AudioClip _home;
        [SerializeField, Tooltip("She springs off the floor.")] private AudioClip _leap;
        [SerializeField, Tooltip("Both boots on the floor, and the current along it.")] private AudioClip _current;
        [SerializeField, Tooltip("The current goes through somebody.")] private AudioClip[] _shock;
        [SerializeField, Tooltip("The rails load.")] private AudioClip _drawIn;
        [SerializeField, Tooltip("They shoot her out.")] private AudioClip _launch;
        [SerializeField, Tooltip("Light to heavy: iron on somebody.")] private AudioClip[] _grip;
        [SerializeField, Tooltip("A hit that tears them off their feet, or down with her.")] private AudioClip _pullDown;
        [SerializeField, Tooltip("Somebody comes down from high up.")] private AudioClip _land;
        [SerializeField, Tooltip("Before each strike of the finisher.")] private AudioClip[] _circle;
        [SerializeField, Tooltip("Light to heavy: the strikes of the finisher.")] private AudioClip[] _strikes;
        [SerializeField, Tooltip("The end of the finisher, when it reaches the floor.")] private AudioClip _lightning;

        private readonly SoundVersions _versions = new();

        /// <summary>Whether a move of this side sounds of iron and current and not of a limb.</summary>
        internal static bool Covers(MoveData move) =>
            move.Effect is MoveEffect.Recall or MoveEffect.DeadDrop or MoveEffect.Railshot;

        internal static bool HasMagnets(FighterData fighter)
        {
            for (var i = 0; i < fighter.Moves.Count; i++)
                if (Covers(fighter.Moves[i])) return true;
            return false;
        }

        /// <summary>What can be heard on this frame of a side, whether it meets somebody or not.</summary>
        internal static MagnetCue CueOf(FighterState side)
        {
            if (!HasMagnets(side.Data)) return MagnetCue.None;
            if (FallPath.SlamsNow(side)) return MagnetCue.Lightning;
            if (side.Action == FighterAction.Finisher) return CueOf(side.Data.Finisher, side.Frame);
            if (side.Action != FighterAction.Attack || !Covers(side.Move)) return MagnetCue.None;

            var frames = side.Move.Frames;
            var isRecall = side.Move.Effect == MoveEffect.Recall;
            var home = isRecall ? frames.FirstActiveFrame + RecallHomeTicks : frames.Total - HomeBeforeEnd;
            if (side.JustReached(home - PlatesHomeTicks)) return MagnetCue.PlatesComeHome;
            if (isRecall) return side.JustReached(frames.FirstActiveFrame - PlatesOutTicks) ? MagnetCue.PlatesLeave : MagnetCue.None;

            var leaves = side.Move.Leap.Leaves + 1;
            if (side.Move.Effect == MoveEffect.Railshot)
                return side.JustReached(leaves - DrawInTicks) ? MagnetCue.DrawIn
                    : side.JustReached(leaves) ? MagnetCue.Launch : MagnetCue.None;

            return side.JustReached(leaves) ? MagnetCue.Leap
                : side.JustReached(frames.FirstActiveFrame + (side.Move.Hits - 1) * side.Move.HitGap) ? MagnetCue.Current : MagnetCue.None;
        }

        private static MagnetCue CueOf(FinisherData finisher, int frame)
        {
            if (frame == finisher.Total - FinisherHomeBeforeEnd - PlatesHomeTicks) return MagnetCue.PlatesComeHome;
            return finisher.StrikeAt(frame + CircleLeadTicks) >= 0 ? MagnetCue.Circle : MagnetCue.None;
        }

        /// <summary>Whether this side meets the floor on this tick at the end of her finisher, together with the lightning.</summary>
        internal static bool IsStruckByLightningNow(FighterState side) =>
            LandingOf(side) > 0f && side.HitBy.Effect == MoveEffect.Finisher;

        /// <summary>How loud the weight of a target of hers is that meets the floor on this tick, or 0. The floor has its
        /// own sound.</summary>
        internal static float LandingOf(FighterState side)
        {
            if (side.Action != FighterAction.Down || !side.JustReached(FallPath.LandTickOf(side))) return 0f;
            if (side.HitBy == null || !HasMagnets(side.Opponent.Data)) return 0f;

            var isSlammed = side.HitBy.Effect == MoveEffect.Finisher || (side.FellFromAir && side.HitBy.Hit.Knockdown > 0);
            return isSlammed ? SlammedVolume : side.FellFromAir ? FellVolume : 0f;
        }

        /// <summary>Call once per tick.</summary>
        public void ShowTick(Fight fight)
        {
            if (fight.HasNewFrames)
            {
                ShowMotion(fight.Fighter);
                ShowMotion(fight.Opponent);
            }

            for (var i = 0; i < fight.Events.Count; i++) React(fight.Events[i]);
        }

        private void ShowMotion(FighterState side)
        {
            var landing = LandingOf(side);
            if (landing > 0f) Play(_land, landing);

            switch (CueOf(side))
            {
                case MagnetCue.PlatesLeave:
                    Play(_leave, 1f);
                    break;
                case MagnetCue.PlatesComeHome:
                    Play(_home, 1f);
                    break;
                case MagnetCue.Leap:
                    Play(_leap, 1f);
                    break;
                case MagnetCue.Current:
                    Play(_current, 1f);
                    break;
                case MagnetCue.DrawIn:
                    Play(_drawIn, 1f);
                    break;
                case MagnetCue.Launch:
                    Play(_launch, 1f);
                    break;
                case MagnetCue.Circle:
                    PlayNext(_circle, CircleVolume);
                    break;
                case MagnetCue.Lightning:
                    Play(_lightning, LightningVolume);
                    break;
            }
        }

        private void React(in CombatEvent combatEvent)
        {
            if (combatEvent.Move == null || !HasMagnets(combatEvent.By.Data)) return;

            switch (combatEvent.Kind)
            {
                case CombatEventKind.HitLanded:
                    PlayHit(combatEvent);
                    break;
                case CombatEventKind.HitBlocked:
                    PlayNext(Covers(combatEvent.Move) ? _shock : _spark, BlockedVolume);
                    break;
                case CombatEventKind.FinisherStarted:
                    PlayNext(_spark, 1f);
                    break;
                case CombatEventKind.FinisherStrike:
                    Play(StepAt(_strikes, combatEvent.Index), StrikeVolume);
                    break;
                case CombatEventKind.FinisherBurst:
                    // The lightning waits for the floor.
                    Play(_pullDown, StrikeVolume);
                    break;
            }
        }

        private void PlayHit(in CombatEvent combatEvent)
        {
            var move = combatEvent.Move;
            switch (move.Effect)
            {
                case MoveEffect.Recall:
                    Play(_grip[0], PlateHitVolume);
                    break;
                case MoveEffect.DeadDrop:
                    Play(StepAt(_grip, HitOf(move, combatEvent.Frame)), 1f);
                    break;
                case MoveEffect.Railshot:
                    Play(_pullDown, 1f);
                    PlayNext(_shock, ShotShockVolume);
                    break;
                default:
                    PlayNext(_spark, SparkVolume);
                    break;
            }
        }

        /// <summary>Which hit of a move with several lands on this frame, counted from 0.</summary>
        internal static int HitOf(MoveData move, int frame) =>
            move.Hits == 1 ? 0 : Mathf.Clamp((frame - move.Frames.FirstActiveFrame) / move.HitGap, 0, move.Hits - 1);

        private static AudioClip StepAt(AudioClip[] steps, int index) => steps[Mathf.Min(index, steps.Length - 1)];

        private void PlayNext(AudioClip[] versions, float volume) => Play(_versions.Next(versions), volume);

        private void Play(AudioClip clip, float volume) => _source.PlayOneShot(clip, volume * _volume);
    }
}
