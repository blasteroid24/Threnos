using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// What only a fighter with a moon sounds of: the stored strike that goes back, and the finisher that brings the moon down. It sits
    /// on the fighter and not in the scene. <see cref="FightSounds"/> plays what every fighter has, and leaves to this what it
    /// <see cref="Covers"/>.
    /// </summary>
    internal sealed class MoonSounds : MonoBehaviour
    {
        // The sounds were made for these times, in ticks.
        /// <summary>From where the hand is at the collar until the palm goes.</summary>
        internal const int DrawnTicks = 12;

        /// <summary>The loudest part of a heavy whoosh meets the blow.</summary>
        internal const int SwingLeadTicks = 10;

        /// <summary>Only the last part of the light's way back is heard. Before it, nothing is.</summary>
        internal const int LightReturnsTicks = 32;

        /// <summary>In ticks of combat, which stands still for a moment on the burst.</summary>
        internal const int RainAfterBurst = 10;

        internal const float OwnVolume = 0.9f;
        private const float SwingVolume = 0.6f;
        private const float QuietestDraw = 0.5f;

        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField, Tooltip("The hand pulls the stored strike out of the collar.")] private AudioClip _drawn;
        [SerializeField, Tooltip("A light strike goes back.")] private AudioClip _answerFaint;
        [SerializeField, Tooltip("A heavy strike goes back.")] private AudioClip _answerFull;
        [SerializeField, Tooltip("The light leaves the collar.")] private AudioClip _moonRises;
        [SerializeField, Tooltip("The way to a blow of the finisher.")] private AudioClip[] _swings;
        [SerializeField, Tooltip("Light to heavy: the blows before the last.")] private AudioClip[] _blows;
        [SerializeField, Tooltip("The target meets the moon.")] private AudioClip _moonCracks;
        [SerializeField, Tooltip("The last blow, before the silence.")] private AudioClip _moonSplits;
        [SerializeField] private AudioClip _lightReturns;
        [SerializeField, Tooltip("It stops where the moon meets the floor.")] private AudioClip _moonFalls;
        [SerializeField, Tooltip("The end of the finisher.")] private AudioClip _moonBursts;
        [SerializeField, Tooltip("The pieces come down.")] private AudioClip _piecesRain;
        [SerializeField, Tooltip("It goes out in the open hand.")] private AudioClip _lastPiece;

        private readonly SoundVersions _versions = new();

        internal static bool HasMoon(FighterData fighter) => fighter.Store != null;

        /// <summary>Whether the move sounds of the stored strike instead of a limb.</summary>
        internal static bool Covers(MoveData move) => move.Effect == MoveEffect.Return;

        /// <summary>Whether the moon came down on them. They are on the floor with the burst, and its sound is their fall.</summary>
        internal static bool CoversFall(FighterState fallen) =>
            FallPath.IsRiddenDown(fallen) && HasMoon(fallen.Opponent.Data);

        /// <summary>What can be heard on this frame of a side, whether it meets somebody or not.</summary>
        internal static MoonCue CueOf(FighterState side)
        {
            if (!HasMoon(side.Data)) return MoonCue.None;
            if (side.Action == FighterAction.Finisher) return CueOf(side.Data.Finisher, side.Frame);
            if (side.Action != FighterAction.Attack || !Covers(side.Move)) return MoonCue.None;

            var goes = side.Move.Frames.FirstActiveFrame;
            return side.JustReached(goes - DrawnTicks) ? MoonCue.AnswerDrawn
                : side.JustReached(goes) ? MoonCue.AnswerGoes : MoonCue.None;
        }

        private static MoonCue CueOf(FinisherData finisher, int frame)
        {
            switch (frame)
            {
                case Moonfall.LightLeaves: return MoonCue.MoonRises;
                case Moonfall.BodyMeetsMoon: return MoonCue.MoonCracks;
                case Moonfall.LightIsBack - LightReturnsTicks: return MoonCue.LightReturns;
                case MoonfallShots.Fall: return MoonCue.MoonFalls;
                case MoonfallShots.Burst + RainAfterBurst: return MoonCue.PiecesRain;
                case Moonfall.LastPieceIsCaught: return MoonCue.LastPiece;
            }

            // The rising moon leads into the first blow, and the crack into the last.
            for (var i = 1; i < finisher.Strikes - 1; i++)
                if (frame == finisher.FirstStrike + i * finisher.StrikeGap - SwingLeadTicks) return MoonCue.Swing;
            return MoonCue.None;
        }

        /// <summary>Call once per tick.</summary>
        public void ShowTick(Fight fight, FighterState side)
        {
            if (fight.HasNewFrames) Show(CueOf(side), side);
            for (var i = 0; i < fight.Events.Count; i++)
                if (fight.Events[i].By == side) React(fight.Events[i]);
        }

        /// <summary>Ends what is still ringing.</summary>
        public void Hush() => _source.Stop();

        private void Show(MoonCue cue, FighterState side)
        {
            switch (cue)
            {
                case MoonCue.AnswerDrawn:
                    Play(_drawn, Mathf.Lerp(QuietestDraw, 1f, ShareOf(side)));
                    break;
                case MoonCue.AnswerGoes:
                    Play(FighterView.IsHeavy(side) ? _answerFull : _answerFaint, 1f);
                    break;
                case MoonCue.MoonRises:
                    Play(_moonRises, OwnVolume);
                    break;
                case MoonCue.Swing:
                    Play(_versions.Next(_swings), SwingVolume);
                    break;
                case MoonCue.MoonCracks:
                    Play(_moonCracks, OwnVolume);
                    break;
                case MoonCue.LightReturns:
                    Play(_lightReturns, OwnVolume);
                    break;
                case MoonCue.MoonFalls:
                    Play(_moonFalls, OwnVolume);
                    break;
                case MoonCue.PiecesRain:
                    Play(_piecesRain, OwnVolume);
                    break;
                case MoonCue.LastPiece:
                    Play(_lastPiece, OwnVolume);
                    break;
            }
        }

        private void React(in CombatEvent combatEvent)
        {
            switch (combatEvent.Kind)
            {
                case CombatEventKind.FinisherStrike:
                    Play(combatEvent.Index < _blows.Length ? _blows[combatEvent.Index] : _moonSplits, OwnVolume);
                    break;
                case CombatEventKind.FinisherBurst:
                    Play(_moonBursts, OwnVolume);
                    break;
            }
        }

        /// <summary>How much of what can be stored goes back.</summary>
        private static float ShareOf(FighterState side) => side.Returned / (float)side.Data.Store.Most;

        private void Play(AudioClip clip, float volume) => _source.PlayOneShot(clip, volume * _volume);

        private void Awake()
        {
            if (_source == null || _blows.Length == 0 || _swings.Length == 0)
                throw new MissingReferenceException($"'{name}' misses sounds of the moon.");
        }
    }
}
