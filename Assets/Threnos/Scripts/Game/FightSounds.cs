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
        private const int QuickWhooshLeadTicks = 5;

        /// <summary>A hit with a longer freeze than this gets a deep thud under it, louder and louder up to the last one.</summary>
        private const int ThudFromHitStop = 4;
        private const int LoudestThudHitStop = 14;
        private const float QuietestHardHit = 0.6f;
        internal const float UnderOwnSound = 0.5f;
        // Quieter than in a normal hit, because the strikes of the finisher have their own sound on top.
        private const float FinisherHitVolume = 0.5f;
        internal const float UnderOwnFinisherVolume = 0.2f;
        internal const float LastBlowVolume = 0.9f;
        internal const float UnderLastBlowVolume = 0.25f;
        // With the thud and the blow it would go over the limit.
        private const float TollVolume = 0.85f;
        private const float DashVolume = 0.45f;
        internal const float FallVolume = 0.9f;
        internal const float FallVolumeUnderLightning = 0.45f;
        // Steps are heard all the time, so they stay under everything else.
        private const float StepVolume = 0.24f;
        private const float LandingVolume = 0.4f;
        private const float HumVolume = 0.32f;
        private const float QuietestHum = 0.45f;
        private const float HumPerTick = 0.05f;

        [SerializeField] private AudioSource _source;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField, Tooltip("For a strike that lands almost at once.")] private AudioClip[] _whooshQuick;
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
        [SerializeField, Tooltip("On the floor of a room that is not an arena.")] private AudioClip[] _steps;
        [SerializeField, Tooltip("On the floor of a room that is not an arena.")] private AudioClip[] _falls;
        [SerializeField] private AudioClip _refused;
        [SerializeField] private AudioClip _lightsOut;
        [SerializeField] private AudioClip _needle;
        [SerializeField] private AudioClip _snap;
        [SerializeField, Tooltip("Low to high: marks bursting.")] private AudioClip[] _bursts;
        [SerializeField, Tooltip("Low to high: the finisher's strikes.")] private AudioClip[] _strikes;
        [SerializeField, Tooltip("The end of the finisher.")] private AudioClip _finalBlow;
        [SerializeField, Tooltip("A guarded strike is stored.")] private AudioClip _store;
        [SerializeField, Tooltip("Plays the hum as long as a strike is stored.")] private AudioSource _humSource;
        [SerializeField, Tooltip("The stored strike is knocked out.")] private AudioClip _lost;
        [SerializeField, Tooltip("A strike is caught out of the air.")] private AudioClip _catch;
        [SerializeField, Tooltip("The palm on the floor.")] private AudioClip _groundToll;
        [SerializeField, Tooltip("For whoever strikes with a lantern.")] private LanternSounds _lantern;
        [SerializeField, Tooltip("For whoever strikes with magnets.")] private MagnetSounds _magnets;
        [SerializeField, Tooltip("For whoever is made of stone.")] private StoneSounds _stone;
        [SerializeField, Tooltip("For whoever throws a paper bomb.")] private PaperSounds _paper;
        [SerializeField, Tooltip("The announcer. Only for a match.")] private AudioClip _fight;
        [SerializeField, Tooltip("The announcer. Only for a match.")] private AudioClip _knockout;

        private readonly SoundVersions _versions = new();

        public void ShowTick(Fight fight)
        {
            PlayMotion(fight, fight.Fighter);
            PlayMotion(fight, fight.Opponent);
            for (var i = 0; i < fight.Events.Count; i++) React(fight, fight.Events[i]);
            _lantern.ShowTick(fight);
            _magnets.ShowTick(fight);
            _stone.ShowTick(fight);
            _paper.ShowTick(fight);
            Hum(fight.Fighter);
        }

        /// <summary>From now on feet and bodies meet this floor.</summary>
        public void StandOn(AudioClip[] steps, AudioClip[] falls)
        {
            _versions.Forget(_steps);
            _versions.Forget(_falls);
            _steps = steps;
            _falls = falls;
        }

        /// <summary>Call once per tick for each fighter.</summary>
        public void ShowFeet(Footfall footfall)
        {
            if (footfall != Footfall.None) PlayNext(_steps, footfall == Footfall.Landing ? LandingVolume : StepVolume);
        }

        /// <summary>Call once per tick of a match.</summary>
        public void Announce(Match match)
        {
            if (match.IsPractice) return;
            if (match.Phase == MatchPhase.Fighting && match.JustReached(0)) Play(_fight, 1f);
            if (match.Phase == MatchPhase.RoundOver && !match.EndedByTime && match.JustReached(KnockoutWordTick))
                Play(_knockout, 1f);
        }

        /// <summary>Ends what is still ringing, when the fight is left or starts over.</summary>
        public void Hush()
        {
            _source.Stop();
            _humSource.Stop();
            _stone.Hush();
        }

        /// <summary>The player hears that something is stored without looking for the light.</summary>
        private void Hum(FighterState side)
        {
            if (side.Data.Store == null) return;

            var wanted = side.Stored == 0 || side.Health == 0
                ? 0f
                : HumVolume * _volume * Mathf.Lerp(QuietestHum, 1f, side.Stored / (float)side.Data.Store.Most);
            if (wanted > 0f && !_humSource.isPlaying)
            {
                _humSource.volume = 0f;
                _humSource.Play();
            }

            if (!_humSource.isPlaying) return;

            _humSource.volume = Mathf.MoveTowards(_humSource.volume, wanted, HumPerTick);
            if (_humSource.volume == 0f) _humSource.Stop();
        }

        private void PlayMotion(Fight fight, FighterState side)
        {
            if (!fight.HasNewFrames) return;

            if (side.Action == FighterAction.Attack)
            {
                if (SoundOf(side.Move) is { } sound)
                {
                    // Heard when it goes off, whether it meets somebody or not.
                    if (side.JustReached(side.Move.Frames.FirstActiveFrame)) Play(sound, 1f);
                }
                else if (fight.HitStop == 0 && !IsSwingCovered(side, side.Move))
                {
                    PlaySwing(side);
                }
            }

            if (side.Action == FighterAction.Finisher &&
                FinisherPath.DashStartingAt(side.Data.Finisher, side.Frame) >= 0)
                PlayNext(_dash, 0.8f);
            if (side.Action is FighterAction.DashForward or FighterAction.DashBack && side.JustReached(1))
                PlayNext(_dash, DashVolume);
            if (side.Action == FighterAction.Down && side.JustReached(FallPath.LandTickOf(side)) && !MoonSounds.CoversFall(side))
            {
                var isStruck = MagnetSounds.IsStruckByLightningNow(side);
                PlayNext(_falls, isStruck ? FallVolumeUnderLightning : FallVolume);
                // The slam of a throw brings its own weight, and so does the lightning. All at once would be too loud, and crackle.
                if (!isStruck && !ThrowArc.LandsNow(side) && !StoneSounds.IsThrownDownNow(side)) PlayNext(_thud, 0.7f);
            }
        }

        private void PlaySwing(FighterState side)
        {
            var move = side.Move;
            if (move.Effect is MoveEffect.Detonate or MoveEffect.Catch) return;

            for (var hit = 0; hit < move.Hits; hit++)
            {
                if (!side.JustReached(SwingTickOf(move) + hit * move.HitGap)) continue;

                PlayNext(WhooshOf(move), 0.7f);
                return;
            }
        }

        private AudioClip[] WhooshOf(MoveData move) =>
            move.Effect == MoveEffect.PassThrough ? _dash
            : IsQuick(move) ? _whooshQuick
            : IsHeavy(move) ? _whooshHeavy : _whooshLight;

        /// <summary>The tick of the move on which its whoosh starts.</summary>
        internal static int SwingTickOf(MoveData move) =>
            move.Frames.FirstActiveFrame - (IsQuick(move) ? QuickWhooshLeadTicks
                : IsHeavy(move) ? HeavyWhooshLeadTicks : LightWhooshLeadTicks);

        /// <summary>Hits before the crest of a normal whoosh could be heard.</summary>
        private static bool IsQuick(MoveData move) => move.Frames.FirstActiveFrame <= LightWhooshLeadTicks;

        private static bool IsHeavy(MoveData move) => move.Hit.HitStop >= HeavyHitStop;

        private void React(Fight fight, in CombatEvent combatEvent)
        {
            var hasOwnFinisher = LanternSounds.HasLantern(combatEvent.By.Data) || MagnetSounds.HasMagnets(combatEvent.By.Data) ||
                StoneSounds.HasStone(combatEvent.By.Data) || PaperSounds.HasPaper(combatEvent.By.Data) ||
                MoonSounds.HasMoon(combatEvent.By.Data);
            switch (combatEvent.Kind)
            {
                case CombatEventKind.HitLanded:
                    PlayHit(combatEvent.By, combatEvent.Move, combatEvent.IsByBomb);
                    PlayWeight(fight, combatEvent.By.Opponent);
                    break;
                case CombatEventKind.HitBlocked:
                    PlayNext(_block, combatEvent.Move.Hit.HitStop >= HardHitStop ? 1f : 0.75f);
                    break;
                // A caught strike is stored too, and the sound of the catch ends with that.
                case CombatEventKind.HitStored when !WasCaught(fight, combatEvent.By):
                    Play(_store, 0.8f);
                    break;
                case CombatEventKind.HitCaught:
                    PlayNext(_block, 0.7f);
                    Play(_catch, 1f);
                    break;
                case CombatEventKind.StoredHitLost when combatEvent.Move != null:
                    Play(_lost, 0.8f);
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
                    PlayNext(_kickHeavy, FinisherHitVolume);
                    Play(_lightsOut, 0.6f);
                    break;
                case CombatEventKind.FinisherStrike:
                    // The last strikes, the knee and the palms, have the whole body behind them.
                    PlayNext(
                        combatEvent.Index >= combatEvent.By.Data.Finisher.Strikes - WholeBodyStrikes ? _kickHeavy : _punchHeavy,
                        hasOwnFinisher ? UnderOwnFinisherVolume : FinisherHitVolume);
                    if (!hasOwnFinisher) Play(StepAt(_strikes, combatEvent.Index), 0.9f);
                    break;
                case CombatEventKind.FinisherBurst:
                    // The burst of the lamps, the lightning, the last stone of the arch, the packet of paper and the moon already have
                    // a blow in them.
                    if (!hasOwnFinisher)
                    {
                        PlayNext(_kickHeavy, UnderLastBlowVolume);
                        Play(_finalBlow, LastBlowVolume);
                    }

                    // The moon has no weight of its own under it, so that the thud and the toll of a knockout are clear.
                    PlayWeight(
                        fight, combatEvent.By.Opponent,
                        hasOwnFinisher && !MoonSounds.HasMoon(combatEvent.By.Data) ? UnderOwnSound : 1f);
                    break;
            }
        }

        private static bool WasCaught(Fight fight, FighterState by)
        {
            for (var i = 0; i < fight.Events.Count; i++)
                if (fight.Events[i].Kind == CombatEventKind.HitCaught && fight.Events[i].By == by) return true;
            return false;
        }

        /// <param name="share">Less for a sound that brings weight of its own.</param>
        private void PlayWeight(Fight fight, FighterState target, float share = 1f)
        {
            var weight = Mathf.InverseLerp(ThudFromHitStop, LoudestThudHitStop, fight.HitStop);
            if (weight > 0f) PlayNext(_thud, weight * share);
            if (target.Health == 0 && !target.IsDummy) Play(_toll, TollVolume);
        }

        private void PlayHit(FighterState by, MoveData move, bool isByBomb)
        {
            // Fire has no fist in it, and neither has a hand that takes hold.
            if (move.Effect is MoveEffect.Flare or MoveEffect.Grab) return;

            if (move.Effect == MoveEffect.Detonate)
            {
                PlayNext(_punchLight, 0.8f);
                Play(_snap, 1f);
                return;
            }

            if (move.Effect == MoveEffect.PassThrough) Play(_needle, 1f);

            var hard = move.Hit.HitStop >= HardHitStop;
            var volume = HitVolumeOf(move);
            // Its own sound already has a blow in it.
            if (isByBomb || SoundOf(move) != null || IsCovered(by, move)) volume *= UnderOwnSound;
            if (IsKick(move)) PlayNext(hard ? _kickHeavy : _kickLight, volume);
            else PlayNext(hard ? _punchHeavy : _punchLight, volume);
        }

        /// <summary>How loud the hit itself is. The thud under it comes on top.</summary>
        internal static float HitVolumeOf(MoveData move) =>
            move.Hit.HitStop < HardHitStop ? 1f
            : Mathf.Lerp(QuietestHardHit, 1f, Mathf.InverseLerp(HardHitStop, LoudestThudHitStop, move.Hit.HitStop));

        private static bool IsKick(MoveData move) => PlaceholderPoses.StrikeFor(move.Id).Limb is
            StrikeLimb.LeftFoot or StrikeLimb.RightFoot or StrikeLimb.RightKnee;

        /// <summary>Whether somebody else plays what this move sounds of.</summary>
        private static bool IsCovered(FighterState side, MoveData move) =>
            LanternSounds.Covers(side, move) || MagnetSounds.Covers(move) || StoneSounds.Covers(side, move) ||
            PaperSounds.Covers(move) || MoonSounds.Covers(move);

        /// <summary>The same for the way to its hit. A stone hand still whooshes like any other.</summary>
        private static bool IsSwingCovered(FighterState side, MoveData move) =>
            LanternSounds.Covers(side, move) || MagnetSounds.Covers(move) || StoneSounds.CoversSwing(side, move) ||
            PaperSounds.CoversSwing(move) || MoonSounds.Covers(move);

        /// <summary>The sound of a move that is made of sound, or null.</summary>
        private AudioClip SoundOf(MoveData move) => StrikesTheFloor(move) ? _groundToll : null;

        /// <summary>A blow that hits all around. Resonance also reaches everybody, but by setting off marks.</summary>
        internal static bool StrikesTheFloor(MoveData move) =>
            move.Effect == MoveEffect.None && move.Hit.Box.Width >= move.Hit.Box.Reach;

        private static AudioClip StepAt(AudioClip[] steps, int index) => steps[Mathf.Min(index, steps.Length - 1)];

        private void PlayNext(AudioClip[] versions, float volume)
        {
            Play(_versions.Next(versions), volume);
        }

        private void Play(AudioClip clip, float volume) => _source.PlayOneShot(clip, volume * _volume);
    }
}
