using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Bako's earth: the rocks he throws, the arch of his finisher, the stone that breaks off him, and what his heavy strikes do
    /// to stone and floor. It only shows what combat did, on combat ticks: three draws, and one more for the shadow.
    /// </summary>
    internal sealed class StoneSpecials : MonoBehaviour
    {
        /// <summary>While a hit freezes the fight, what flies off it nearly hangs in the air.</summary>
        private const float FrozenPace = 0.22f;
        private const float SlowPace = 0.5f;

        private const int CrackLife = 120;
        private const float SlamCrack = 2.2f;
        private const float StampCrack = 1.1f;
        private const float RehearsalDistance = 0.6f;

        [SerializeField] private StoneParts _parts;
        [SerializeField] private Transform _leftHand;
        [SerializeField] private Transform _rightHand;
        [SerializeField] private Transform _leftFoot;
        [SerializeField] private Transform _rightFoot;
        [SerializeField] private Material _rock;
        [SerializeField] private Material _crack;
        [SerializeField] private Material _dustPuff;
        [SerializeField] private StoneStrike[] _strikes;

        private StoneDust _dust;
        private FloorCracks _cracks;
        private Rubble _rubble;
        private RockThrows _throws;
        private LastArch _arch;
        private bool _isVisible = true;
        private MoveData _move;
        private int _lastFrame;

        /// <summary>The player's own choice: 0 leaves only a faint light in the floor, 1 is all of it.</summary>
        public float FlashShare { private get; set; } = 1f;

        public bool IsVisible
        {
            set
            {
                _isVisible = value;
                if (!value) HideAll();
            }
        }

        /// <summary>Whether a rock and not a limb struck on this tick.</summary>
        public bool StrikesFar => _throws.HasHit || _arch.HasHit;

        /// <summary>Where that was.</summary>
        public Vector3 Place => _arch.HasHit ? _arch.Place : _throws.Place;

        /// <summary>Meters above the heads that have to be in the picture.</summary>
        public float Headroom => Mathf.Max(_throws.Headroom, _arch.NeedsAbove);

        internal int LooseCount => _rubble.Count;
        internal int ShownCount => _rubble.Shown;
        internal int CrackCount => _cracks.Count;
        internal int HeldCount => _throws.HeldCount;
        internal StoneParts Parts => _parts;

        public void ResetTo(FighterState side)
        {
            HideAll();
            _throws.Forget();
            _arch.Forget();
            _move = null;
            _lastFrame = 0;
            _parts.ResetTo(side);
        }

        /// <summary>Draws everything once, so the first rock of a fight comes without a pause.</summary>
        public void Rehearse()
        {
            var at = transform.position + transform.forward * RehearsalDistance;
            _rubble.Tick(0f);
            _rubble.Show(_throws.Big, new Pose(at, Quaternion.identity), 1f);
            _cracks.Open(at, 1f, 2);
            _dust.Blow(at, Vector3.zero, 1f, 2, 0.5f);
            Upload();
        }

        /// <summary>Call once per combat tick, when the body has its pose.</summary>
        /// <param name="frame">The frame to show, which in slow motion can lie between two.</param>
        /// <param name="limb">The fist or foot of the current strike.</param>
        public void Tick(Fight fight, FighterState side, float frame, Vector3 limb)
        {
            if (!_isVisible) return;

            var pace = fight.HitStop > 0 ? FrozenPace : fight.IsSlow ? SlowPace : 1f;
            _dust.Tick(pace);
            _cracks.Tick(pace);
            _rubble.Tick(pace);
            _parts.Tick(side, GroundSpace.ToWorld(side.Position) - GroundSpace.ToWorld(side.Opponent.Position), _rubble, _dust);
            _throws.Tick(fight, side, frame, (_leftHand.position + _rightHand.position) / 2f, FrontFoot(side));
            _arch.Tick(side, frame, transform.position);
            Strike(fight, side, limb);
            Slam(fight, side);
            Upload();
        }

        private void Awake()
        {
            _dust = new StoneDust(transform, _dustPuff);
            _cracks = new FloorCracks(transform, _crack);
            _rubble = new Rubble(transform, _rock, _dust);
            _throws = new RockThrows(_rubble, _cracks, _dust);
            _arch = new LastArch(_rubble, _cracks, _dust);
        }

        private void OnDestroy()
        {
            _dust?.Dispose();
            _cracks?.Dispose();
            _rubble?.Dispose();
        }

        private void Upload()
        {
            _rubble.Upload();
            _dust.Upload();
            _cracks.Upload(HitEffects.LightLeft(FlashShare));
        }

        private void HideAll()
        {
            _dust.Clear();
            _cracks.Clear();
            _rubble.Clear();
        }

        /// <summary>The floor under a stomp, and stone against a body.</summary>
        private void Strike(Fight fight, FighterState side, Vector3 limb)
        {
            var move = side.Action == FighterAction.Attack ? side.Move : null;
            if (move != _move || side.Frame < _lastFrame) _lastFrame = 0;
            _move = move;
            if (move != null)
            {
                var index = StrikeOf(move);
                var hits = move.Frames.FirstActiveFrame;
                if (index >= 0 && _strikes[index].Crack > 0f && _lastFrame < hits && side.Frame >= hits)
                    BreakTheFloor(FrontFoot(side), _strikes[index].Crack);
                _lastFrame = side.Frame;
            }

            for (var i = 0; i < fight.Events.Count; i++)
            {
                var hit = fight.Events[i];
                if (hit.By != side || hit.Kind is not (CombatEventKind.HitLanded or CombatEventKind.HitBlocked)) continue;

                var index = StrikeOf(hit.Move);
                if (index < 0 || (_strikes[index].Part >= 0 && !_parts.IsOn(_strikes[index].Part))) continue;

                // A guard takes half of it.
                var share = hit.Kind == CombatEventKind.HitLanded ? 1f : 0.5f;
                var back = GroundSpace.ToWorld(side.Position) - GroundSpace.ToWorld(side.Opponent.Position);
                var strike = _strikes[index];
                _rubble.Grit(limb, back.normalized + Vector3.up * 0.8f, 1f, Mathf.RoundToInt(strike.Grit * share), 0.05f, 4.5f);
                _dust.Cloud(limb, Vector3.up * 0.3f, 2 + strike.Grit / 6, 0.22f, strike.Dust * share, 32, 0.42f);
            }
        }

        /// <summary>Whoever he throws breaks the floor where they land.</summary>
        private void Slam(Fight fight, FighterState side)
        {
            var other = side.Opponent;
            if (!fight.HasAdvanced || other.Action != FighterAction.Down || other.HitBy == null ||
                other.HitBy.Effect != MoveEffect.Grab || other.Frame != FallPath.LandTickOf(other))
                return;

            BreakTheFloor(GroundSpace.ToWorld(other.Position), SlamCrack);
        }

        /// <summary>The floor under the front foot, before the first round.</summary>
        public void Stamp()
        {
            if (_isVisible) BreakTheFloor(_leftFoot.position, StampCrack);
        }

        private void BreakTheFloor(Vector3 at, float size)
        {
            at.y = 0f;
            _cracks.Open(at, size, CrackLife);
            _dust.Ring(at, 7, 1.5f * size, 0.5f * size, 40, 0.46f);
            _rubble.Grit(at, Vector3.up, 0.8f, Mathf.RoundToInt(6f * size), 0.075f, 3.6f);
        }

        private int StrikeOf(MoveData move)
        {
            for (var i = 0; i < _strikes.Length; i++)
                if (_strikes[i].MoveId == move.Id) return i;
            return -1;
        }

        /// <summary>The one nearer to the opponent. That is the one he stamps with.</summary>
        private Vector3 FrontFoot(FighterState side)
        {
            var ahead = GroundSpace.ToWorld(side.Opponent.Position) - GroundSpace.ToWorld(side.Position);
            var foot = Vector3.Dot(_leftFoot.position - _rightFoot.position, ahead) > 0f ? _leftFoot.position : _rightFoot.position;
            foot.y = 0f;
            return foot;
        }
    }
}
