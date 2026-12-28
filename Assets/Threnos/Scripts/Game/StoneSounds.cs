using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The stone hand and the armor of a fighter of stone, the throws, and the rock out of the floor.
    /// <see cref="FightSounds"/> plays what every fighter has, and leaves to this what it <see cref="Covers"/>.</summary>
    internal sealed class StoneSounds : MonoBehaviour
    {
        // The sounds were made for these times, in ticks.
        /// <summary>The scrape is loudest this long after it starts, when the hand goes through somebody.</summary>
        internal const int ScrapeLeadTicks = 10;

        /// <summary>From the stamp until the first block is punched away.</summary>
        internal const int BlocksLeadTicks = 12;

        /// <summary>A block is heard passing from here on, and is nearest a little later.</summary>
        internal const int PassesAfterTicks = 5;

        /// <summary>A part breaks this long after the hit, so that it is heard beside it.</summary>
        internal const int CrackDelayTicks = 3;
        internal const int DustAfterLastStrikeTicks = 10;
        internal const int KeystoneLeadTicks = 14;
        internal const int ArchFallsAfterBurstTicks = 6;

        private const string LowSweep = "low-sweep";

        /// <summary>The place of the shoulder in the order in which the parts break off.</summary>
        private const int ShoulderPart = 2;

        private const float HandVolume = 0.8f;
        // The scrape is still loud when this hits.
        private const float SweepHandVolume = 0.6f;
        private const float GuardedVolume = 0.6f;
        private const float BootVolume = 0.75f;
        private const float StompVolume = 0.8f;
        private const float ShoulderVolume = 0.8f;
        private const float FinisherGrabVolume = 0.8f;
        private const float CrackVolume = 0.75f;
        private const float BlocksRiseVolume = 0.9f;
        private const float PunchedVolume = 0.85f;
        private const float BlockPassesVolume = 0.8f;
        private const float BlockHitVolume = 0.85f;
        private const float BurstVolume = 0.9f;
        private const float BoulderHitVolume = 0.75f;
        private const float BoulderGuardedVolume = 0.5f;
        private const float ArchVolume = 0.9f;
        private const float ArchFallsVolume = 0.45f;

        // The common fall, blow and toll sound at the same moment, and all of it together must not clip.
        private const float SlamVolume = 0.6f;
        private const float ThrownVolume = 0.6f;
        internal const float KeystoneVolume = 0.72f;

        [SerializeField] private AudioSource _source;
        [SerializeField, Tooltip("Its clip is the boulder that is pulled out. On its own, because it stops when he is hit.")]
        private AudioSource _pullSource;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;
        [SerializeField, Tooltip("The stone hand meets a body.")] private AudioClip[] _hand;
        [SerializeField, Tooltip("Stone meets a guard.")] private AudioClip[] _guarded;
        [SerializeField] private AudioClip[] _boot;
        [SerializeField, Tooltip("The boot comes down, and the floor cracks.")] private AudioClip[] _stomp;
        [SerializeField, Tooltip("The stone shoulder meets a body.")] private AudioClip[] _shoulder;
        [SerializeField, Tooltip("The stone hand along the floor.")] private AudioClip[] _scrape;
        [SerializeField, Tooltip("The bare hand takes hold.")] private AudioClip[] _grab;
        [SerializeField, Tooltip("Somebody is lifted over the shoulder.")] private AudioClip _heave;
        [SerializeField, Tooltip("Somebody is driven into the floor.")] private AudioClip _slam;
        [SerializeField, Tooltip("Somebody comes down behind him.")] private AudioClip _thrown;
        [SerializeField, Tooltip("A part of the armor breaks off.")] private AudioClip[] _part;
        [SerializeField, Tooltip("The last part breaks off.")] private AudioClip _lastPart;
        [SerializeField, Tooltip("Two blocks break out of the floor.")] private AudioClip _blocksRise;
        [SerializeField, Tooltip("First and second: a block is punched away.")] private AudioClip[] _punched;
        [SerializeField, Tooltip("A block flies past.")] private AudioClip _blockPasses;
        [SerializeField, Tooltip("A block meets a body.")] private AudioClip[] _blockHit;
        [SerializeField, Tooltip("A rock breaks on a guard, at the edge of the arena, or in his hands.")] private AudioClip[] _burst;
        [SerializeField, Tooltip("The boulder leaves his hands.")] private AudioClip _boulderThrow;
        [SerializeField, Tooltip("The boulder meets somebody.")] private AudioClip _boulderHit;
        [SerializeField, Tooltip("Light to heavy: the blocks of the finisher.")] private AudioClip[] _arch;
        [SerializeField, Tooltip("In the silence of the finisher.")] private AudioClip _dust;
        [SerializeField, Tooltip("Before the end of the finisher.")] private AudioClip _keystoneFalls;
        [SerializeField, Tooltip("The end of the finisher.")] private AudioClip _keystone;
        [SerializeField, Tooltip("After the end of the finisher.")] private AudioClip _archFalls;

        private readonly SoundVersions _versions = new();
        private readonly RockEnds _fighterRocks = new();
        private readonly RockEnds _opponentRocks = new();
        private bool _hadFighterRock;
        private bool _hadOpponentRock;

        /// <summary>Ticks until a part is heard breaking off, or 0.</summary>
        private int _crackIn;
        private int _crackingPart;
        private bool _isLastPart;

        internal static bool HasStone(FighterData fighter) => fighter.Armor != null;

        /// <summary>Whether a hit of this move sounds of stone and not only of a limb.</summary>
        internal static bool Covers(FighterState side, MoveData move) => BlowOf(side, move) != StoneBlow.None;

        /// <summary>Whether it has a sound of its own on the way to its hit, instead of the whoosh of a limb.</summary>
        internal static bool CoversSwing(FighterState side, MoveData move) =>
            BlowOf(side, move) is StoneBlow.Block or StoneBlow.Boulder || Scrapes(side, move);

        /// <summary>Stone that has broken off is not heard any more.</summary>
        internal static StoneBlow BlowOf(FighterState side, MoveData move)
        {
            if (!HasStone(side.Data)) return StoneBlow.None;
            if (move.Effect == MoveEffect.Grab) return StoneBlow.Grab;
            if (move.Effect == MoveEffect.Rocks) return move.Hits > 1 ? StoneBlow.Block : StoneBlow.Boulder;

            return move.Id switch
            {
                "stone-cross" or LowSweep when !side.IsBare => StoneBlow.Hand,
                "shoulder-charge" when side.ArmorPartsLost <= ShoulderPart => StoneBlow.Shoulder,
                "boot" => StoneBlow.Boot,
                "stomp" => StoneBlow.Stomp,
                _ => StoneBlow.None,
            };
        }

        private static bool Scrapes(FighterState side, MoveData move) =>
            move.Id == LowSweep && BlowOf(side, move) == StoneBlow.Hand;

        /// <summary>What can be heard on this frame of a side, whether it meets somebody or not.</summary>
        internal static StoneCue CueOf(FighterState side)
        {
            if (!HasStone(side.Data)) return StoneCue.None;
            if (side.Action == FighterAction.Finisher) return CueOf(side.Data.Finisher, side.Frame);
            if (side.Action != FighterAction.Attack) return StoneCue.None;

            var hits = side.Move.Frames.FirstActiveFrame;
            return BlowOf(side, side.Move) switch
            {
                StoneBlow.Hand when side.JustReached(hits - ScrapeLeadTicks) && Scrapes(side, side.Move) => StoneCue.Scrape,
                StoneBlow.Stomp when side.JustReached(hits) => StoneCue.Stomp,
                StoneBlow.Block when side.JustReached(hits - BlocksLeadTicks) => StoneCue.BlocksRise,
                StoneBlow.Boulder when side.JustReached(1) => StoneCue.BoulderPull,
                _ => StoneCue.None,
            };
        }

        private static StoneCue CueOf(FinisherData finisher, int frame) =>
            frame == finisher.LastStrike + DustAfterLastStrikeTicks ? StoneCue.Dust
            : frame == finisher.BurstFrame - KeystoneLeadTicks ? StoneCue.KeystoneFalls
            : frame == finisher.BurstFrame + ArchFallsAfterBurstTicks ? StoneCue.ArchFalls
            : StoneCue.None;

        /// <summary>Whether a rock is out of the floor that would fall apart if he were hit now.</summary>
        internal static bool HoldsRock(FighterState side)
        {
            if (side.Action != FighterAction.Attack || side.Move.Effect != MoveEffect.Rocks || !HasStone(side.Data)) return false;

            var move = side.Move;
            var raised = move.Hits > 1 ? move.Frames.FirstActiveFrame - BlocksLeadTicks : 1;
            return side.Frame >= raised && side.Frame < move.Frames.FirstActiveFrame + (move.Hits - 1) * move.HitGap;
        }

        /// <summary>Whether a block of this side is on its way past somebody.</summary>
        internal static bool HasPassingBlock(FighterState side)
        {
            for (var i = 0; i < side.Rocks.Count; i++)
            {
                var rock = side.Rocks[i];
                if (rock.IsFlying && rock.Move.Hits > 1 && rock.Flown == PassesAfterTicks * rock.Move.FlySpeed) return true;
            }

            return false;
        }

        /// <summary>Whether this side is lifted over a shoulder from this tick on.</summary>
        internal static bool IsHeavedNow(FighterState side) => WasGrabbed(side) && side.HitBy.PullTo < 0 && side.JustReached(1);

        /// <summary>Whether this side meets the floor on this tick after a grab. The floor has its own sound.</summary>
        internal static bool IsThrownDownNow(FighterState side) => WasGrabbed(side) && side.JustReached(FallPath.LandTickOf(side));

        private static bool WasGrabbed(FighterState side) =>
            side.Action == FighterAction.Down && side.HitBy?.Effect == MoveEffect.Grab && HasStone(side.Opponent.Data);

        /// <summary>Call once per tick.</summary>
        public void ShowTick(Fight fight)
        {
            if (fight.HasNewFrames)
            {
                ShowMotion(fight.Fighter, ref _hadFighterRock);
                ShowMotion(fight.Opponent, ref _hadOpponentRock);
            }

            if (_fighterRocks.BreaksNow(fight, fight.Fighter)) PlayNext(_burst, BurstVolume);
            if (_opponentRocks.BreaksNow(fight, fight.Opponent)) PlayNext(_burst, BurstVolume);
            if (_pullSource.isPlaying && !PullsBoulder(fight.Fighter) && !PullsBoulder(fight.Opponent)) _pullSource.Stop();

            // Before the events, so that a new crack waits its whole time.
            Crack();
            for (var i = 0; i < fight.Events.Count; i++) React(fight.Events[i]);
        }

        /// <summary>Ends what is still ringing on its own source.</summary>
        public void Hush()
        {
            _pullSource.Stop();
            _crackIn = 0;
        }

        private static bool PullsBoulder(FighterState side) =>
            side.Action == FighterAction.Attack && BlowOf(side, side.Move) == StoneBlow.Boulder;

        private void ShowMotion(FighterState side, ref bool hadRock)
        {
            var isHit = side.Action is FighterAction.HitStun or FighterAction.Airborne or FighterAction.Caught or FighterAction.Down;
            if (hadRock && isHit) PlayNext(_burst, BurstVolume);
            hadRock = HoldsRock(side);

            if (HasPassingBlock(side)) Play(_blockPasses, BlockPassesVolume);
            if (IsHeavedNow(side)) Play(_heave, 1f);
            if (IsThrownDownNow(side))
            {
                if (side.HitBy.PullTo < 0) Play(_thrown, ThrownVolume);
                else Play(_slam, SlamVolume);
            }

            switch (CueOf(side))
            {
                case StoneCue.Scrape:
                    PlayNext(_scrape, 1f);
                    break;
                case StoneCue.Stomp:
                    PlayNext(_stomp, StompVolume);
                    break;
                case StoneCue.BlocksRise:
                    Play(_blocksRise, BlocksRiseVolume);
                    break;
                case StoneCue.BoulderPull:
                    _pullSource.volume = _volume;
                    _pullSource.Play();
                    break;
                case StoneCue.Dust:
                    Play(_dust, 1f);
                    break;
                case StoneCue.KeystoneFalls:
                    Play(_keystoneFalls, 1f);
                    break;
                case StoneCue.ArchFalls:
                    Play(_archFalls, ArchFallsVolume);
                    break;
            }
        }

        private void Crack()
        {
            if (_crackIn == 0 || --_crackIn > 0) return;

            if (_isLastPart) Play(_lastPart, CrackVolume);
            else Play(_part[_crackingPart % _part.Length], CrackVolume);
        }

        private void React(in CombatEvent combatEvent)
        {
            var by = combatEvent.By;
            if (combatEvent.Move == null || !HasStone(by.Data)) return;

            switch (combatEvent.Kind)
            {
                case CombatEventKind.HitLanded:
                    PlayHit(by, combatEvent.Move);
                    break;
                case CombatEventKind.HitBlocked:
                    PlayBlocked(BlowOf(by, combatEvent.Move));
                    break;
                case CombatEventKind.ArmorBroken:
                    // Several parts can break at once. The last one is heard.
                    _crackIn = CrackDelayTicks;
                    _crackingPart = combatEvent.Index;
                    _isLastPart = combatEvent.Index == by.Data.Armor.Parts - 1;
                    break;
                case CombatEventKind.RockThrown when combatEvent.Move.Hits > 1:
                    Play(StepAt(_punched, combatEvent.Index), PunchedVolume);
                    break;
                case CombatEventKind.RockThrown:
                    Play(_boulderThrow, 1f);
                    break;
                case CombatEventKind.FinisherStarted:
                    PlayNext(_grab, FinisherGrabVolume);
                    break;
                case CombatEventKind.FinisherStrike:
                    Play(StepAt(_arch, combatEvent.Index), ArchVolume);
                    break;
                case CombatEventKind.FinisherBurst:
                    Play(_keystone, KeystoneVolume);
                    break;
            }
        }

        private void PlayHit(FighterState by, MoveData move)
        {
            switch (BlowOf(by, move))
            {
                case StoneBlow.Hand:
                    PlayNext(_hand, Scrapes(by, move) ? SweepHandVolume : HandVolume);
                    break;
                case StoneBlow.Shoulder:
                    PlayNext(_shoulder, ShoulderVolume);
                    break;
                case StoneBlow.Boot:
                    PlayNext(_boot, BootVolume);
                    break;
                case StoneBlow.Grab:
                    PlayNext(_grab, 1f);
                    break;
                case StoneBlow.Block:
                    PlayNext(_blockHit, BlockHitVolume);
                    break;
                case StoneBlow.Boulder:
                    Play(_boulderHit, BoulderHitVolume);
                    break;
            }
        }

        private void PlayBlocked(StoneBlow blow)
        {
            switch (blow)
            {
                case StoneBlow.Hand or StoneBlow.Shoulder:
                    PlayNext(_guarded, GuardedVolume);
                    break;
                case StoneBlow.Block:
                    PlayNext(_burst, BurstVolume);
                    break;
                case StoneBlow.Boulder:
                    Play(_boulderHit, BoulderGuardedVolume);
                    break;
            }
        }

        private static AudioClip StepAt(AudioClip[] steps, int index) => steps[Mathf.Min(index, steps.Length - 1)];

        private void PlayNext(AudioClip[] versions, float volume) => Play(_versions.Next(versions), volume);

        private void Play(AudioClip clip, float volume) => _source.PlayOneShot(clip, volume * _volume);
    }
}
