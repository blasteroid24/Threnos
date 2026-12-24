using System.Linq;
using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Shows a fighter's combat state on its body. It moves on combat ticks, never on time,
    /// so slow motion and single steps show exactly what the fight is doing.</summary>
    internal sealed class FighterView : MonoBehaviour
    {
        private const float SettlePerTick = 0.3f;
        private const float WindUpShare = 0.68f;
        private const float FollowThrough = 0.1f;
        private const float HoldShare = 0.22f;
        private const float StrideLength = 0.42f;
        private const float StrideSwing = 0.17f;
        private const float StrideLift = 0.09f;
        private const float BreathTicks = 110f;

        private const float MostDashLean = 20f;
        private const int TicksPerAfterimage = 2;
        private const int TicksPerDashImage = 3;
        private const int PassAfterimages = 4;
        private const int TurnBackTicks = 24;

        private const int CaptureEaseShare = 2;
        private const int CaptureFadeOutTicks = 9;
        private const float ReturnShare = 0.5f;

        private const float MostTurnPerTick = 12f;
        private const float LeastTurnBackPerTick = 0.6f;
        private const float TurnBackShare = 0.09f;
        private const float LyingAngle = 88f;
        private const float LyingHeight = 0.13f;
        private const int ReactionEaseTicks = 3;
        private const float ReactPerTick = 0.55f;
        private const float RecoilHoldShare = 0.25f;
        private const float LightestHit = 0.55f;
        private const int HeavyHitStop = 8;

        /// <summary>Farther than any strike reaches, in millimeters: the opponent stepped out of its way.</summary>
        private const int NothingInTheWay = 10000;
        private const float NothingNear = NothingInTheWay * GroundSpace.MetersPerUnit;

        /// <summary>Whoever takes one of the greatest hits, like a knockout, trembles until this much of the freeze is left.
        /// After every jab it would look like a body that never stops buzzing.</summary>
        private const int CalmHitStop = 10;
        private const float TremblePerTick = 0.0015f;
        private const float MostTremble = 0.012f;

        /// <summary>The weakest stored strike must still be seen from the side camera.</summary>
        private const float FaintestStore = 0.4f;
        private const float StoreGlidePerTick = 0.07f;

        /// <summary>Meters in one tick. Nobody gets that far without being thrown.</summary>
        private const float LeastThrow = 0.8f;

        /// <summary>In meters. Whoever hangs lower than this when a finisher ends just falls over.</summary>
        private const float LeastDrop = 0.2f;

        /// <summary>A finisher can catch somebody in the air, and holds them at another height.</summary>
        private const float LiftPerTick = 0.35f;

        /// <summary>A bit of the tick count, so it changes sides every second tick.</summary>
        private const int TrembleSideBit = 2;

        [SerializeField] private FighterBody _body;
        [SerializeField, Tooltip("Optional.")] private PowerSeams _seams;
        [SerializeField, Tooltip("Moves with real animation. The others use poses.")] private CapturedMove[] _captured;
        [SerializeField, Tooltip("Optional. Without it, standing and walking use poses.")] private Footwork _footwork;
        [SerializeField, Tooltip("Optional. Without it, being hit uses poses.")] private Reactions _reactions;
        [SerializeField, Tooltip("Optional. Without it, the finisher uses poses.")]
        private CapturedFinisher _finisher;
        [SerializeField, Tooltip("Optional.")] private Afterimages _afterimages;
        [SerializeField, Tooltip("Optional. A lantern that strikes far from the body.")] private LanternChain _lantern;
        [SerializeField, Tooltip("Optional. What that lantern sets on fire.")] private LanternFire _fire;
        [SerializeField, Tooltip("Optional. Electricity on the body.")] private PlateArcs _arcs;
        [SerializeField, Tooltip("Optional. Stays flat on the floor when the body falls.")] private Transform _shadow;

        private PlaceholderPose _pose = PlaceholderPoses.Stance;
        private PlaceholderPose _poseBeforeMove = PlaceholderPoses.Stance;
        private MoveData _move;
        private int _lastFrame;
        private Vector3 _place;
        private float _shownFrame;
        private Vector3 _finisherPlace;
        private float _pace;
        private Quaternion _facing;
        private float _aside;
        private bool _turnsBack;
        private Quaternion _shadowFlat;
        private float _shadowHeight;
        private bool _moveStarts;
        private float _stride;
        private int _breath;
        private StrikeLimb _limb;
        private FootworkPlayer _feet;
        private FinisherPlayer _finale;
        private ReactionPlayer _flinches;
        private Renderer[] _renderers;
        private float _storeLight;
        private FighterView _target;
        private bool _isPrepared;
        private float _lift;
        private float _droppedFrom;
        private bool _wasCaught;
        private readonly FlightLean _lean = new FlightLean();
        private bool _isThrown;
        private Vector3 _thrownFrom;

        /// <summary>The fist, foot, elbow or knee of the current strike, or the lantern, or where the magnets are.</summary>
        public Vector3 StrikePoint =>
            _lantern != null && _lantern.Strikes ? _lantern.Place
            : _arcs != null && _arcs.StrikesFar ? _arcs.Place : _body.PointOf(_limb);

        /// <summary>Meters off the floor, for somebody who was kicked into the air or is lifted by a finisher.</summary>
        public float Lift { get; private set; }

        /// <summary>The body on the other side, or null for a dummy.</summary>
        public FighterView Target
        {
            private get => _target;
            set
            {
                _target = value;
                LearnToHang();
            }
        }

        /// <summary>Whether the specials are fire.</summary>
        public bool Burns => _fire != null;

        /// <summary>Whether every hit gives off electricity.</summary>
        public bool IsElectric => _arcs != null;

        /// <summary>What the feet did on the last tick.</summary>
        public Footfall Footfall => _feet == null ? Footfall.None : _feet.Footfall;

        /// <summary>Whether it can be seen. It keeps moving either way.</summary>
        public bool IsVisible
        {
            set
            {
                foreach (var part in _renderers) part.enabled = value;
                if (_lantern != null) _lantern.IsVisible = value;
                if (_fire != null) _fire.IsVisible = value;
                if (_arcs != null) _arcs.IsVisible = value;
            }
        }

        /// <summary>The player's own choice: 0 leaves only a faint light, 1 is all of it.</summary>
        public float FlashShare
        {
            set
            {
                if (_fire != null) _fire.FlashShare = value;
                if (_arcs != null) _arcs.FlashShare = value;
            }
        }

        /// <summary>Stands turned away from the opponent, as in the menu. Counts from the next <see cref="ResetTo"/> on.</summary>
        /// <param name="degrees">Clockwise, seen from above.</param>
        public void StandAside(float degrees)
        {
            _aside = degrees;
            _turnsBack = false;
        }

        /// <summary>Turns to the opponent, over the next moments.</summary>
        public void TurnBack() => _turnsBack = true;

        public void ResetTo(Fight fight, FighterState side)
        {
            _pose = PlaceholderPoses.Stance;
            _move = null;
            _lastFrame = 0;
            _stride = 0f;
            if (_turnsBack) _aside = 0f;
            _facing = Aside(FacingOf(side));
            _place = GroundSpace.ToWorld(side.Position);
            _isThrown = false;
            _lift = 0f;
            _droppedFrom = 0f;
            _wasCaught = false;
            _lean.Forget();
            Place(fight, side);
            if (_afterimages != null) _afterimages.Clear();
            _body.Forget();
            if (_feet != null) _body.Apply(_pose, _feet.Settle(), SurfaceOf(side));
            else _body.Apply(_pose);
            _flinches?.Stop();
            if (_lantern != null) _lantern.Forget();
            if (_fire != null) _fire.Forget();
            if (_arcs != null) _arcs.Forget();
            PlaceShadow();
            _storeLight = StoreLightOf(side);
            ShowPower(side);
        }

        public void ShowTick(Fight fight, FighterState side)
        {
            var before = transform.position;
            // In slow motion combat waits on every other tick. The view goes on by half a frame on those, or a fall would be
            // seen at half the frame rate. It runs ahead and not behind, or it would skip a piece when the slow motion ends.
            _pace = fight.IsSlow ? 0.5f : 1f;
            _shownFrame = fight.IsSlow && !fight.HasAdvanced ? side.Frame + 0.5f : side.Frame;
            if (side.Action == FighterAction.Finisher)
            {
                ShowFinisher(fight, side);
            }
            else
            {
                Turn(fight, side);
                Place(fight, side);
                if (side.Action == FighterAction.Attack) ShowMove(side);
                else if (IsReacting(side)) ShowReaction(side);
                else ShowStance(side.Action, Vector3.Distance(before, transform.position));
            }

            ShowBody(fight, side, Vector3.Distance(before, transform.position));
            Vector3? other = Target == null ? null : Target._body.Middle;
            if (_lantern != null) _lantern.Tick(fight, side, _shownFrame, other);
            if (_fire != null) _fire.Tick(fight, side, _lantern.Place, _lantern.IsOut, other);
            if (_arcs != null) _arcs.Tick(fight, side, _shownFrame, other);
            PlaceShadow();
            ShowAfterimages(fight, side, before);
            ShowPower(side);
        }

        /// <summary>Takes the whole figure out of the scene, with everything it left behind, or brings it back.</summary>
        public bool IsPresent
        {
            set
            {
                if (!value && gameObject.activeSelf && _afterimages != null) _afterimages.Clear();
                gameObject.SetActive(value);
            }
        }

        /// <summary>Draws an afterimage and a flame once, so the first ones of a fight come without a pause.</summary>
        public void Rehearse()
        {
            if (_afterimages != null) _afterimages.Leave();
            if (_fire != null) _fire.Rehearse();
            if (_arcs != null) _arcs.Rehearse();
        }

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            if (_shadow != null)
            {
                _shadowFlat = _shadow.rotation;
                _shadowHeight = _shadow.position.y;
            }

            if (_footwork != null) _feet = new FootworkPlayer(_footwork);
            if (_finisher != null) _finale = new FinisherPlayer(_finisher);
            if (_reactions != null) _flinches = new ReactionPlayer(_reactions);

            var clips = _captured.Select(captured => captured.Clip);
            if (_footwork != null) clips = clips.Concat(_footwork.Clips);
            if (_finisher != null) clips = clips.Concat(_finisher.Clips);
            if (_reactions != null) clips = clips.Concat(_reactions.Clips);
            _body.Prepare(clips);
            _isPrepared = true;
            LearnToHang();
        }

        /// <summary>The other one's finisher can bring a clip for this body.</summary>
        private void LearnToHang()
        {
            if (_isPrepared && VictimClip != null) _body.Learn(VictimClip);
        }

        private AnimationClip VictimClip => _target == null || _target._finisher == null ? null : _target._finisher.Victim;

        private void ShowBody(Fight fight, FighterState side, float moved)
        {
            var action = side.Action;
            if (IsReacting(side))
            {
                _feet?.Settle();
                _finale?.Stop();
                if (_flinches != null && _flinches.TryTick(
                        side, fight.HitStop, _shownFrame, _droppedFrom > LeastDrop, _wasCaught ? VictimClip : null, out var moment))
                    _body.Apply(
                        _pose, moment,
                        side.Action is FighterAction.Down or FighterAction.Airborne or FighterAction.Caught
                            ? NothingNear : SurfaceOf(side));
                else _body.Apply(_pose, ReactionEaseTicks);
                return;
            }

            _flinches?.Stop();

            var attacks = action == FighterAction.Attack || action == FighterAction.Finisher;
            if (!attacks && _feet != null)
            {
                _body.Apply(_pose, _feet.Tick(side, moved), SurfaceOf(side));
                return;
            }

            var rest = _feet != null ? _feet.Settle() : default;
            var captured = CapturedFor(side.Move.Id);
            if (action == FighterAction.Finisher)
            {
                if (captured != null && _finale != null)
                    _body.Apply(_pose, _finale.Tick(
                        captured, side.Data.Finisher, _shownFrame, _pace, rest, SurfaceOnScreen(side)));
                else _body.Apply(_pose);
                return;
            }

            _finale?.Stop();
            if (captured != null) _body.Apply(_pose, FrameOf(captured, rest, side));
            else _body.Apply(_pose);
        }

        private CapturedMove CapturedFor(string moveId)
        {
            foreach (var captured in _captured)
                if (captured.MoveId == moveId) return captured;
            return null;
        }

        private CapturedFrame FrameOf(CapturedMove captured, in ClipMoment rest, FighterState side)
        {
            var frames = side.Move.Frames;
            var frame = _shownFrame;
            var time = captured.TimeAt(frames, frame);
            var step = frame > 1f ? time - captured.TimeAt(frames, frame - _pace) : time;
            var fadeOut = Mathf.SmoothStep(0f, 1f, (frames.Total - frame) / CaptureFadeOutTicks);

            var surface = SurfaceOf(side);
            // Setting off marks works from anywhere, and sound travels by itself, so nothing has to touch the target.
            var stepIn = side.Move.Effect == MoveEffect.Detonate || captured.WorksFromAfar
                ? 0f
                : Mathf.Max(0f, side.Move.Hit.Box.Reach * GroundSpace.MetersPerUnit - captured.Reach);
            var stepBack = Mathf.Clamp(captured.Reach - surface, -stepIn, captured.MostStepBack);
            var gone = frame <= frames.FirstActiveFrame
                ? frame / frames.FirstActiveFrame
                // Stays there until the limb is folded away, then returns.
                : Mathf.Min(1f, (frames.Total - frame) / (frames.Recovery * ReturnShare));
            return new CapturedFrame(
                new ClipMoment(captured.Clip, time, step, frames.FirstActiveFrame / CaptureEaseShare),
                rest, _moveStarts, fadeOut,
                stepBack * Mathf.SmoothStep(0f, 1f, gone), surface);
        }

        private static float SurfaceOf(FighterState side) => GapTo(side) * GroundSpace.MetersPerUnit;

        /// <summary>How far a strike goes before it meets the opponent's body.</summary>
        private static int GapTo(FighterState side)
        {
            var radius = side.Opponent.Data.Movement.HurtRadius;
            if (side.Action == FighterAction.Attack)
            {
                var (_, aside) = side.Position.Locate(side.Opponent.Position, side.Aim);
                if (aside > radius + side.Move.Hit.Box.Width) return NothingInTheWay;
            }

            return side.Position.DistanceTo(side.Opponent.Position) - radius;
        }

        /// <summary>Like <see cref="SurfaceOf"/>, but from where the finisher shows the fighter.</summary>
        private float SurfaceOnScreen(FighterState side) =>
            Vector3.Distance(transform.position, GroundSpace.ToWorld(side.Opponent.Position))
            - side.Opponent.Data.Movement.HurtRadius * GroundSpace.MetersPerUnit;

        private void ShowPower(FighterState side)
        {
            if (_seams == null) return;
            if (side.Data.Store == null)
            {
                _seams.Show(side.Power / (float)side.Data.MaxPower);
                return;
            }

            _storeLight = Mathf.MoveTowards(_storeLight, StoreLightOf(side), StoreGlidePerTick);
            _seams.Show(_storeLight);
        }

        /// <summary>A fighter who stores hits wears the stored one as light. In the finisher every toll fills it further,
        /// and the burst empties it.</summary>
        private static float StoreLightOf(FighterState side)
        {
            var store = side.Data.Store;
            if (store == null) return 0f;
            if (side.Action != FighterAction.Finisher)
                return side.Stored == 0 ? 0f : Mathf.Lerp(FaintestStore, 1f, side.Stored / (float)store.Most);

            var finisher = side.Data.Finisher;
            if (side.Frame < finisher.FirstStrike || side.Frame >= finisher.BurstFrame) return 0f;
            var tolls = Mathf.Min(finisher.Strikes, 1 + (side.Frame - finisher.FirstStrike) / finisher.StrikeGap);
            return Mathf.Lerp(FaintestStore, 1f, tolls / (float)finisher.Strikes);
        }

        /// <summary>The way combat has the fighter turned: along an attack's line, or else to the opponent.</summary>
        private static Quaternion FacingOf(FighterState side) => Quaternion.LookRotation(
            side.Action == FighterAction.Attack
                ? GroundSpace.ToWorld(side.Aim)
                : GroundSpace.ToWorld(side.Opponent.Position) - GroundSpace.ToWorld(side.Position),
            Vector3.up);

        /// <summary>Turns quickly but visibly when the opponent goes around. Passing them is one jump, and so is the
        /// turn after it.</summary>
        private void Turn(Fight fight, FighterState side)
        {
            // Nobody turns while they fly, lie on the floor or are held.
            if (side.Action is FighterAction.Caught or FighterAction.Airborne) return;
            if (side.Action == FighterAction.Down && FallPath.RiseAt(side.Frame, side.StunTicks) == 0f) return;

            if (_turnsBack)
                _aside = Mathf.MoveTowards(_aside, 0f, LeastTurnBackPerTick + TurnBackShare * Mathf.Abs(_aside));

            var most = PassesOpponent(fight, side) ? 180f : MostTurnPerTick;
            _facing = Quaternion.RotateTowards(_facing, Aside(FacingOf(side)), most);
        }

        /// <summary>In a fight this changes nothing, not even the last digit.</summary>
        private Quaternion Aside(Quaternion facing) =>
            _aside == 0f ? facing : Quaternion.AngleAxis(_aside, Vector3.up) * facing;

        private static bool PassesOpponent(Fight fight, FighterState side)
        {
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var hit = fight.Events[i];
                if (hit.Kind == CombatEventKind.HitLanded && hit.By == side && hit.Move.Effect == MoveEffect.PassThrough)
                    return true;
            }

            return false;
        }

        private void Place(Fight fight, FighterState side)
        {
            var last = _place;
            _place = GroundSpace.ToWorld(side.Position);
            var position = fight.IsSlow && fight.HasAdvanced ? Vector3.Lerp(last, _place, 0.5f) : _place;
            FollowThrow(side, last);
            if (_isThrown) position = ThrowArc.At(_thrownFrom, _place, _shownFrame);
            FollowLift(fight, side);
            position += Vector3.up * Lift;
            var facing = _facing;
            // A clip of a fall already lies down by itself.
            if (side.Action is FighterAction.Down or FighterAction.Airborne && _reactions == null)
            {
                var lying = side.Action == FighterAction.Down ? FallPath.LyingAt(side) : side.Frame / (float)side.StunTicks;
                position += Vector3.up * (LyingHeight * lying);
                facing *= Quaternion.Euler(-LyingAngle * lying, 0f, 0f);
            }

            if (_reactions != null && _reactions.HasAirHit)
            {
                _lean.Tick(side, _shownFrame, fight.HitStop > 0 ? 0f : _pace);
                _lean.Apply(ref position, ref facing);
            }

            if (fight.HitStop > CalmHitStop && side.HitBy != null)
            {
                var tremble = Mathf.Min(MostTremble, TremblePerTick * (fight.HitStop - CalmHitStop));
                position += facing * Vector3.forward * ((fight.HitStop & TrembleSideBit) == 0 ? -tremble : tremble);
            }

            transform.SetPositionAndRotation(position, facing);
        }

        /// <summary>In a flight combat knows the height. In a finisher only the view does.</summary>
        private void FollowLift(Fight fight, FighterState side)
        {
            var last = _lift;
            _wasCaught = side.Action == FighterAction.Caught || _wasCaught && side.Action == FighterAction.Down;
            switch (side.Action)
            {
                case FighterAction.Caught:
                    var most = Target == null || Target._finisher == null ? 0f : Target._finisher.TargetLift;
                    var attacker = side.Opponent;
                    _lift = Mathf.Lerp(_lift, FinisherLift.At(attacker.Data.Finisher, attacker.Frame, most), LiftPerTick);
                    _droppedFrom = _lift;
                    break;
                case FighterAction.Down when _droppedFrom > LeastDrop:
                    _lift = FinisherLift.Falling(_droppedFrom, _shownFrame, FallPath.LandTickOf(side));
                    break;
                default:
                    _lift = side.Height * GroundSpace.MetersPerUnit;
                    _droppedFrom = 0f;
                    break;
            }

            // The same half step as on the floor.
            Lift = fight.IsSlow && fight.HasAdvanced && _droppedFrom == 0f ? Mathf.Lerp(last, _lift, 0.5f) : _lift;
        }

        /// <summary>Combat puts somebody who is thrown over a shoulder on the other side at once.</summary>
        private void FollowThrow(FighterState side, Vector3 last)
        {
            if (side.Action != FighterAction.Down || side.Frame >= ThrowArc.Ticks) _isThrown = false;
            else if (side.Frame == 0 && !_isThrown && side.HitBy?.PullTo < 0 && Vector3.Distance(last, _place) > LeastThrow)
            {
                _isThrown = true;
                _thrownFrom = last;
            }
        }

        /// <summary>On the floor, under the middle of the body.</summary>
        private void PlaceShadow()
        {
            if (_shadow == null) return;

            var middle = _body.Middle;
            _shadow.SetPositionAndRotation(new Vector3(middle.x, _shadowHeight, middle.z), _shadowFlat);
        }

        private static bool IsReacting(FighterState side) => side.Action is
            FighterAction.HitStun or FighterAction.Airborne or FighterAction.BlockStun or FighterAction.Caught or
            FighterAction.Down;

        private void ShowReaction(FighterState side)
        {
            _move = null;
            _lastFrame = 0;
            var wanted = side.Action switch
            {
                FighterAction.BlockStun => Recoil(PlaceholderPoses.BlockHit, PlaceholderPoses.Guard, side),
                FighterAction.Caught => CaughtPose(side.Opponent),
                FighterAction.Down => FallPose(side),
                FighterAction.Airborne => PlaceholderPose.Blend(
                    HitPose(side.HitBy), PlaceholderPoses.Lying, side.Frame / (float)side.StunTicks),
                _ => Recoil(HitPose(side.HitBy), PlaceholderPoses.Stance, side),
            };
            _pose = PlaceholderPose.Blend(_pose, wanted, ReactPerTick);
        }

        private static PlaceholderPose HitPose(MoveData move) => PlaceholderPoses.HitBy(
            move.Hit.Box, Mathf.Lerp(LightestHit, 1f, move.Hit.HitStop / (float)HeavyHitStop));

        /// <summary>Holds the hit for a moment, then finds back to where it can act again.</summary>
        private static PlaceholderPose Recoil(in PlaceholderPose hit, in PlaceholderPose rest, FighterState side)
        {
            var passed = side.Frame / (float)side.StunTicks;
            return PlaceholderPose.Blend(
                hit, rest, Mathf.SmoothStep(0f, 1f, (passed - RecoilHoldShare) / (1f - RecoilHoldShare)));
        }

        /// <summary>Thrown about by each strike, and sagging in between and in the silence.</summary>
        private static PlaceholderPose CaughtPose(FighterState attacker)
        {
            var finisher = attacker.Data.Finisher;
            var sinceFirst = attacker.Frame - finisher.FirstStrike;
            if (sinceFirst < 0) return PlaceholderPoses.Dazed;

            var strike = Mathf.Min(sinceFirst / finisher.StrikeGap, finisher.Strikes - 1);
            var passed = (sinceFirst - strike * finisher.StrikeGap) / (float)finisher.StrikeGap;
            return PlaceholderPose.Blend(
                PlaceholderPoses.CaughtBy(strike), PlaceholderPoses.Dazed, Mathf.SmoothStep(0f, 1f, passed));
        }

        private static PlaceholderPose FallPose(FighterState side)
        {
            var from = side.FellFromAir ? PlaceholderPoses.Lying : side.HitBy != null ? HitPose(side.HitBy) : PlaceholderPoses.Dazed;
            var rise = FallPath.RiseAt(side.Frame, side.StunTicks);
            if (rise == 0f)
                return PlaceholderPose.Blend(from, PlaceholderPoses.Lying, Mathf.Min(1f, side.Frame / (float)FallPath.LandTick));

            return rise < 0.5f
                ? PlaceholderPose.Blend(PlaceholderPoses.Lying, PlaceholderPoses.Crouch, rise * 2f)
                : PlaceholderPose.Blend(
                    PlaceholderPoses.Crouch, PlaceholderPoses.Stance, Mathf.SmoothStep(0f, 1f, rise * 2f - 1f));
        }

        private void ShowMove(FighterState side)
        {
            _moveStarts = side.Move != _move || side.Frame < _lastFrame;
            if (_moveStarts) _poseBeforeMove = _pose;
            _move = side.Move;
            _lastFrame = side.Frame;

            var poses = PlaceholderPoses.StrikeFor(_move.Id);
            var captured = CapturedFor(_move.Id);
            _limb = captured != null && captured.IsMirrored ? OtherSideOf(poses.Limb) : poses.Limb;
            var strike = StopAtSurface(poses.Strike, GapTo(side));
            var frames = _move.Frames;

            switch (frames.PhaseAt(side.Frame))
            {
                case MovePhase.Startup:
                    _pose = SwingPose(
                        _poseBeforeMove, poses.WindUp, strike, side.Frame / (float)frames.FirstActiveFrame);
                    break;
                case MovePhase.Active:
                    _pose = strike;
                    break;
                default:
                    // The body carries on a little past the hit and hangs there before it returns. That pause is
                    // what makes a strike look heavy.
                    var recovery = (side.Frame - frames.Startup - frames.Active) / (float)frames.Recovery;
                    var past = StopAtSurface(
                        PlaceholderPose.Blend(poses.WindUp, strike, 1f + FollowThrough),
                        GapTo(side));
                    var rest = PlaceholderPoses.Stance;
                    rest.Turn = poses.EndTurn;
                    _pose = recovery < HoldShare
                        ? PlaceholderPose.Blend(strike, past, recovery / HoldShare)
                        : PlaceholderPose.Blend(
                            past, rest, Mathf.SmoothStep(0f, 1f, (recovery - HoldShare) / (1f - HoldShare)));
                    break;
            }
        }

        private static StrikeLimb OtherSideOf(StrikeLimb limb) => limb switch
        {
            StrikeLimb.LeftHand => StrikeLimb.RightHand,
            StrikeLimb.RightHand => StrikeLimb.LeftHand,
            StrikeLimb.LeftElbow => StrikeLimb.RightElbow,
            StrikeLimb.RightElbow => StrikeLimb.LeftElbow,
            StrikeLimb.LeftFoot => StrikeLimb.RightFoot,
            StrikeLimb.RightFoot => StrikeLimb.LeftFoot,
            _ => limb,
        };

        /// <summary>A slow gather, then a snap that covers most of its distance in the last frames.</summary>
        private static PlaceholderPose SwingPose(
            in PlaceholderPose from, in PlaceholderPose windUp, in PlaceholderPose strike, float progress)
        {
            if (progress < WindUpShare)
                return PlaceholderPose.Blend(from, windUp, Mathf.SmoothStep(0f, 1f, progress / WindUpShare));

            var snap = (progress - WindUpShare) / (1f - WindUpShare);
            return PlaceholderPose.Blend(windUp, strike, snap * snap * snap);
        }

        private void ShowFinisher(Fight fight, FighterState side)
        {
            _move = null;
            _lastFrame = 0;
            var frame = side.Frame;
            var finisher = side.Data.Finisher;

            PlaceForFinisher(fight, side, _shownFrame);
            if (_finisher != null && _finisher.Whole != null)
            {
                _pose = PlaceholderPoses.Stance;
                return;
            }

            if (frame <= finisher.LastStrike + finisher.StrikeGap)
            {
                // Each strike belongs to the ticks just before it, and is held until the next dash.
                var toFirst = frame + FinisherPath.DashLeadTicks - finisher.FirstStrike;
                if (toFirst < 0) return;

                var strike = Mathf.Min(toFirst / finisher.StrikeGap, finisher.Strikes - 1);
                var poses = _finisher != null
                    ? PlaceholderPoses.StrikeFor(_finisher.StrikeAt(strike).MoveId)
                    : PlaceholderPoses.FinisherStrike(strike);
                _limb = poses.Limb;
                var toStrike = finisher.FirstStrike + strike * finisher.StrikeGap - frame;
                var gap = Mathf.RoundToInt(SurfaceOnScreen(side) / GroundSpace.MetersPerUnit);
                _pose = SwingPose(
                    poses.WindUp, poses.WindUp, StopAtSurface(poses.Strike, gap),
                    1f - Mathf.Clamp01(toStrike / (float)FinisherPlayer.WindUpTicks));
                return;
            }

            var back = PlaceholderPoses.Stance;
            back.Turn = 360f;
            var turn = Mathf.InverseLerp(finisher.Total - TurnBackTicks, finisher.Total, frame);
            _pose = PlaceholderPose.Blend(PlaceholderPoses.Listening, back, Mathf.SmoothStep(0f, 1f, turn));
        }

        /// <summary>Moves the fighter around the target, leaning into each dash.</summary>
        private void PlaceForFinisher(Fight fight, FighterState side, float frame)
        {
            var finisher = side.Data.Finisher;
            var target = GroundSpace.ToWorld(side.Opponent.Position);
            var away = GroundSpace.ToWorld(side.Position) - target;
            var (angle, radius) = FinisherPath.At(
                finisher, frame, away.magnitude, _finisher != null ? _finisher.StandOff : 0f);
            var last = _finisherPlace;
            _finisherPlace = target + Quaternion.Euler(0f, angle, 0f) * away.normalized * radius;
            // Whoever is beaten slides away from the blow, and the winner keeps the distance.
            var position = fight.IsSlow && fight.HasAdvanced ? Vector3.Lerp(last, _finisherPlace, 0.5f) : _finisherPlace;

            var facing = Quaternion.LookRotation(target - position, Vector3.up);
            var progress = FinisherPath.DashProgress(finisher, side.Frame);
            if (progress > 0f)
            {
                var tilt = MostDashLean * Mathf.Sin(progress * Mathf.PI);
                var across = Vector3.Cross(Vector3.up, position - transform.position);
                facing = Quaternion.AngleAxis(tilt, across) * facing;
            }

            transform.SetPositionAndRotation(position, facing);
            _place = GroundSpace.ToWorld(side.Position);
            _facing = FacingOf(side);
        }

        /// <summary>Leaves copies of the body in a finisher's dashes and in a move that passes the target.</summary>
        private void ShowAfterimages(Fight fight, FighterState side, Vector3 before)
        {
            if (_afterimages == null) return;

            _afterimages.Tick();
            if (side.Action == FighterAction.Finisher)
            {
                var progress = FinisherPath.DashProgress(side.Data.Finisher, side.Frame);
                if (progress > 0f && progress < 1f && side.Frame % TicksPerAfterimage == 0) _afterimages.Leave();
                return;
            }

            if (PassesOpponent(fight, side)) _afterimages.LeaveAlong(before, transform.position, PassAfterimages);
            else if (side.Action is FighterAction.DashForward or FighterAction.DashBack && fight.HasAdvanced &&
                side.Frame % TicksPerDashImage == 0)
                _afterimages.Leave();
        }

        private void ShowStance(FighterAction action, float moved)
        {
            _move = null;
            _lastFrame = 0;
            _pose.Turn = 0f;

            var target = action == FighterAction.Guard ? PlaceholderPoses.Guard : PlaceholderPoses.Stance;
            if (moved > 0f)
            {
                var direction = action is FighterAction.WalkBack or FighterAction.DashBack ? -1f : 1f;
                _stride += direction * moved / StrideLength * Mathf.PI;
                Swing(ref target.LeftFoot, _stride);
                Swing(ref target.RightFoot, _stride + Mathf.PI);
            }

            _breath++;
            target.Hips.y += 0.008f * Mathf.Sin(_breath / BreathTicks * 2f * Mathf.PI);
            _pose = PlaceholderPose.Blend(_pose, target, SettlePerTick);
        }

        private static void Swing(ref Vector3 foot, float phase)
        {
            foot.z += StrideSwing * Mathf.Sin(phase);
            foot.y += StrideLift * Mathf.Max(0f, Mathf.Cos(phase));
        }

        /// <summary>Keeps fists and feet from going through the opponent when the fighter stands close.</summary>
        private static PlaceholderPose StopAtSurface(PlaceholderPose pose, int gap)
        {
            var surface = Mathf.Max(0.3f, gap * GroundSpace.MetersPerUnit);
            var facingAway = pose.Turn > 90f;
            pose.LeftHand = Stop(pose.LeftHand, surface, facingAway);
            pose.RightHand = Stop(pose.RightHand, surface, facingAway);
            pose.RightFoot = Stop(pose.RightFoot, surface, facingAway);
            return pose;
        }

        private static Vector3 Stop(Vector3 point, float surface, bool facingAway)
        {
            point.z = facingAway ? Mathf.Max(point.z, -surface) : Mathf.Min(point.z, surface);
            return point;
        }
    }
}
