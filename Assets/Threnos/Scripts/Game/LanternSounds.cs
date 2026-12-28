using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The chain, the glass and the fire of a fighter who strikes with a lantern. <see cref="FightSounds"/> plays
    /// what every fighter has, and leaves the moves to this that <see cref="Covers"/>.</summary>
    internal sealed class LanternSounds : MonoBehaviour
    {
        /// <summary>A swing of the finisher is loudest this long after it starts, when it goes through the target.</summary>
        private const int SwingLeadTicks = 9;
        /// <summary>The first blow of the finisher leaves room for what comes.</summary>
        private const float OpeningVolume = 0.5f;
        private const float SwingVolume = 0.85f;
        private const float HomeVolume = 0.7f;
        private const float BlockedVolume = 0.5f;
        private const float BurnVolume = 0.8f;

        // The common fall and blow sound at the same moment, and all of it together must not clip.
        private const float SlamVolume = 0.65f;
        internal const float BurstVolume = 0.85f;

        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField] private AudioClip[] _cast;
        [SerializeField, Tooltip("It hits, and the chain pulls them in.")] private AudioClip[] _pull;
        [SerializeField, Tooltip("It hits, and no more.")] private AudioClip[] _hit;
        [SerializeField, Tooltip("Back into the hand after a miss.")] private AudioClip[] _comesHome;
        [SerializeField] private AudioClip _lash;
        [SerializeField, Tooltip("The stream of fire.")] private AudioClip _breath;
        [SerializeField, Tooltip("The stream meets somebody.")] private AudioClip[] _burn;
        [SerializeField, Tooltip("It hits, and they are thrown over the shoulder.")] private AudioClip _haul;
        [SerializeField, Tooltip("They come down.")] private AudioClip _slam;
        [SerializeField, Tooltip("Before each strike of the finisher.")] private AudioClip[] _swings;
        [SerializeField, Tooltip("Light to heavy: the strikes of the finisher.")] private AudioClip[] _strikes;
        [SerializeField, Tooltip("The chain goes around them.")] private AudioClip _wind;
        [SerializeField, Tooltip("The flames fly in.")] private AudioClip _rush;
        [SerializeField, Tooltip("The end of the finisher.")] private AudioClip _burst;

        private readonly SoundVersions _versions = new();

        /// <summary>Whether a move of this side sounds of the lantern and not of a limb.</summary>
        internal static bool Covers(FighterState side, MoveData move) => HasLantern(side.Data) && LanternChain.UsesLantern(move);

        internal static bool HasLantern(FighterData fighter)
        {
            for (var i = 0; i < fighter.Moves.Count; i++)
                if (fighter.Moves[i].Effect == MoveEffect.Cast) return true;
            return false;
        }

        /// <summary>What can be heard on this frame of a side, whether it meets somebody or not.</summary>
        internal static LanternCue CueOf(FighterState side)
        {
            if (!HasLantern(side.Data)) return LanternCue.None;
            if (side.Action == FighterAction.Finisher) return CueOf(side.Data.Finisher, side.Frame);
            if (side.Action != FighterAction.Attack || !LanternChain.UsesLantern(side.Move)) return LanternCue.None;

            var move = side.Move;
            if (side.LanternComesHome && side.JustReached(move.Frames.Startup + move.Frames.Active + 1)) return LanternCue.ComesHome;

            var (cue, lead) = move.Effect switch
            {
                MoveEffect.Flare => (LanternCue.Breath, LanternFire.BreathLeadTicks),
                MoveEffect.Lash => (LanternCue.Lash, LanternChain.SwingTicks),
                MoveEffect.Finisher => (LanternCue.Swing, SwingLeadTicks),
                _ => (LanternCue.Cast, LanternChain.FlightTicks),
            };
            return side.JustReached(move.Frames.FirstActiveFrame - lead) ? cue : LanternCue.None;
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

        private static LanternCue CueOf(FinisherData finisher, int frame)
        {
            if (frame == finisher.BurstFrame - LanternFire.RushTicks) return LanternCue.Rush;
            if (frame == LanternSwings.WindFrame(finisher)) return LanternCue.Wind;
            return finisher.StrikeAt(frame + SwingLeadTicks) >= 0 ? LanternCue.Swing : LanternCue.None;
        }

        private void ShowMotion(FighterState side)
        {
            if (ThrowArc.LandsNow(side.Opponent)) Play(_slam, SlamVolume);
            switch (CueOf(side))
            {
                case LanternCue.Cast:
                    PlayNext(_cast, 1f);
                    break;
                case LanternCue.Lash:
                    Play(_lash, 1f);
                    break;
                case LanternCue.Breath:
                    Play(_breath, 1f);
                    break;
                case LanternCue.ComesHome:
                    PlayNext(_comesHome, HomeVolume);
                    break;
                case LanternCue.Swing:
                    PlayNext(_swings, SwingVolume);
                    break;
                case LanternCue.Wind:
                    Play(_wind, 1f);
                    break;
                case LanternCue.Rush:
                    Play(_rush, 1f);
                    break;
            }
        }

        private void React(in CombatEvent combatEvent)
        {
            if (combatEvent.Move == null || !Covers(combatEvent.By, combatEvent.Move)) return;

            var burns = combatEvent.Move.Effect == MoveEffect.Flare;
            switch (combatEvent.Kind)
            {
                case CombatEventKind.HitLanded when burns:
                    PlayNext(_burn, BurnVolume);
                    break;
                case CombatEventKind.HitLanded when combatEvent.Move.PullTo < 0:
                    Play(_haul, 1f);
                    break;
                case CombatEventKind.HitLanded:
                    PlayNext(combatEvent.Move.PullTo > 0 ? _pull : _hit, 1f);
                    break;
                case CombatEventKind.HitBlocked:
                    PlayNext(burns ? _burn : _hit, BlockedVolume);
                    break;
                case CombatEventKind.FinisherStarted:
                    PlayNext(_hit, OpeningVolume);
                    break;
                case CombatEventKind.FinisherStrike:
                    Play(_strikes[Mathf.Min(combatEvent.Index, _strikes.Length - 1)], 0.9f);
                    break;
                case CombatEventKind.FinisherBurst:
                    Play(_burst, BurstVolume);
                    break;
            }
        }

        private void PlayNext(AudioClip[] versions, float volume) => Play(_versions.Next(versions), volume);

        private void Play(AudioClip clip, float volume) => _source.PlayOneShot(clip, volume * _volume);
    }
}
