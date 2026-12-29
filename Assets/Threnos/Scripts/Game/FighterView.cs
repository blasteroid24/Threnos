using System.Linq;
using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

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

        /// <summary>After a wrong guess online, this share of the way is left after each tick: about a tenth after 8.</summary>
        private const float HopLeftPerTick = 0.75f;
        private const float FarthestHop = 1f;
        private const int TicksPerAfterimage = 2;
        private const int TicksPerDashImage = 3;
        private const int PassAfterimages = 4;
        private const int TurnBackTicks = 24;

        /// <summary>Copies hang behind a leap from this long before it hits, and behind each strike of a finisher that goes around the target.</summary>
        private const int ImageLeadTicks = 8;
        private const int ImageAfterTicks = 4;

        /// <summary>Meters the hips are up in the highest flight that the camera shows without climbing.</summary>
        private const float UsualHips = 1.3f;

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

        /// <summary>Whoever takes one of the greatest hits, like a knockout, goes on shaking until this much of the freeze is left.</summary>
        private const int CalmHitStop = 10;

        /// <summary>How hard a blow is, read from its freeze: a jab, the heaviest strike, and whatever is above that.</summary>
        private const int LightFreeze = 3;
        private const int HeavyFreeze = 11;
        private const float LightForce = 0.35f;
        private const float GreatestForce = 1.3f;

        /// <summary>Arms that are ready for it take a part of a guarded blow.</summary>
        private const float GuardedForce = 0.6f;

        /// <summary>How hard the floor meets a body that is thrown, and one that sinks down over its own legs.</summary>
        private const float ThrownFloorForce = 0.5f;
        private const float SunkFloorForce = 0.3f;

        /// <summary>How much a blow drives along the way of the limb, against the way to the opponent. A hook turns the head.</summary>
        private const float LimbShare = 0.6f;

        /// <summary>The weakest stored strike must still be seen from the side camera.</summary>
        private const float FaintestStore = 0.4f;
        private const float StoreGlidePerTick = 0.07f;

        /// <summary>From this part of the most he can keep on, a stored hit goes back as a heavy one.</summary>
        private const float HeavyStoreShare = 0.5f;

        /// <summary>The gesture of the opening scene lights the body up for this long. What it has of its own stays.</summary>
        private const float GestureLightTicks = 5f;
        private const float GestureLightHolds = 18f;
        private const float GestureLightFades = 30f;

        /// <summary>From the joint of the head up to the eyes, in meters.</summary>
        private const float EyesAboveJoint = 0.1f;
        private const float UsualFaceHeight = 1.6f;

        /// <summary>Meters a body gives way at least when its strike is caught, so the arm does not fold up.</summary>
        private const float LeastCaughtStepBack = 0.2f;

        /// <summary>Meters in one tick. Less is only the rounding of a place.</summary>
        private const float LeastStep = 0.0001f;

        /// <summary>Meters in one tick. Nobody gets that far without being thrown.</summary>
        private const float LeastThrow = 0.8f;

        /// <summary>In meters. Whoever hangs lower than this when a finisher ends just falls over.</summary>
        private const float LeastDrop = 0.2f;

        /// <summary>Everybody can be hit from the same distance, but a side-on stance has head and chest farther back than that. A blow
        /// goes there after them. In meters: how far back they usually are, and the most it follows.</summary>
        private const float UsualSetback = 0.03f;
        private const float MostSetback = 0.16f;
        private const float SetbackPerTick = 0.3f;

        /// <summary>Off the floor, in millimeters. A blow that begins above this is for the trunk or the head, not for a leg.</summary>
        private const int TrunkHeight = 700;

        /// <summary>From the clip of a miss to that of the throw, which are close to each other at the grip.</summary>
        private const int GripEaseTicks = 4;

        /// <summary>A finisher can catch somebody in the air, and holds them at another height.</summary>
        private const float LiftPerTick = 0.35f;

        private const int NoGesture = int.MaxValue / 2;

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
        [SerializeField, Tooltip("Optional. Rocks out of the floor, and stone that breaks off the body.")]
        private StoneSpecials _stone;
        [SerializeField, Tooltip("Optional. Bombs, blades and copies of folded paper.")] private PaperSpecials _paper;
        [SerializeField, Tooltip("Optional. A stored hit that runs along the arms.")] private ArmSound _armSound;
        [SerializeField, Tooltip("Optional. A finisher that brings the moon down.")] private Moonfall _moonfall;
        [SerializeField, Tooltip("What only this fighter sounds of.")] private FighterSounds _sounds;
        [SerializeField, Tooltip("Optional. A small picture beside the power bar, made of one element.")] private VisualTreeAsset _sign;
        [SerializeField, Tooltip("What the common effects of a hit look like.")] private StrikeStyle _strikeStyle;
        [SerializeField, Tooltip("Optional. Rings on the floor around a move that strikes it.")] private FloorRing _floorRing;
        [SerializeField, Tooltip("Optional. Expressions.")] private FaceShapes _face;
        [SerializeField, Tooltip("Optional. Stays flat on the floor when the body falls.")] private Transform _shadow;

        private PlaceholderPose _pose = PlaceholderPoses.Stance;
        private PlaceholderPose _poseBeforeMove = PlaceholderPoses.Stance;
        private MoveData _move;
        private int _lastFrame;
        private Vector3 _place;
        private Vector3 _hop;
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
        private bool _isHidden;
        private bool _isThrown;
        private bool _isBlownAway;
        private Vector3 _thrownFrom;
        private readonly CarriedBody _carried = new CarriedBody();
        private readonly CatchPlayer _catch = new CatchPlayer();
        private CapturedMove _catching;
        private CapturedMove _struckWith;
        private bool _throws;
        private int _carriedFrame;
        private int _firstFrame;
        private Vector3 _shift;
        private float _shiftTicks;
        private float _setback;
        private float _standsBack;
        private BetweenTicks _between;
        private int _openingTicksLeft;
        private int _gestureTick = NoGesture;
        private Vector3 _strikeBefore;
        private Vector3 _strikeWay;

        /// <summary>The fist, foot, elbow or knee of the current strike, or the lantern, or where the magnets are.</summary>
        public Vector3 StrikePoint =>
            _lantern != null && _lantern.Strikes ? _lantern.Place
            : _arcs != null && _arcs.StrikesFar ? _arcs.Place
            : _stone != null && _stone.StrikesFar ? _stone.Place
            : _paper != null && _paper.StrikesFar ? _paper.Place : _body.PointOf(_limb);

        /// <summary>Where a paper bomb is, or was when it burst.</summary>
        public Vector3 BombPoint => _paper == null ? default : _paper.BombPlace;

        /// <summary>Meters off the floor, for somebody who was kicked into the air or is lifted by a finisher.</summary>
        public float Lift { get; private set; }

        /// <summary>Meters off the floor in a leap of the fighter's own. The clip leaves the floor by itself.</summary>
        public float LeapLift { get; private set; }

        /// <summary>Meters above a usual flight, in a leap or a finisher that goes over the target's head.</summary>
        public float Climb { get; private set; }

        /// <summary>Whether a finisher takes the fighter over and around the target, far to both sides.</summary>
        public bool NeedsRoom { get; private set; }

        /// <summary>Where a finisher wants the camera.</summary>
        public FinisherShot Shot => _moonfall == null ? default : _moonfall.Shot;

        /// <summary>Where the camera is now.</summary>
        public Vector3 ViewPoint
        {
            set
            {
                if (_moonfall != null) _moonfall.ViewPoint = value;
            }
        }

        /// <summary>On the floor, under the middle of the body.</summary>
        public Vector3 FloorPoint => new Vector3(_body.Middle.x, 0f, _body.Middle.z);

        /// <summary>The body on the other side, or null for a dummy. This one learns what the other can do to it, and forgets what the
        /// last one could, so call <see cref="ResetTo"/> before it is shown again.</summary>
        public FighterView Target
        {
            private get => _target;
            set
            {
                if (value != null && value == _target) return;

                _target = value;
                LearnToHang();
            }
        }

        /// <summary>The dark patch at the feet, which every arena colors in its own way. Null when there is none.</summary>
        public Renderer SoftShadow => _shadow == null ? null : _shadow.GetComponentInChildren<Renderer>(true);

        /// <summary>What only this fighter sounds of. <see cref="FightSounds"/> plays it together with the rest.</summary>
        public FighterSounds Sounds => _sounds;

        /// <summary>What only this fighter shows beside the power bar. Null for a fighter who needs nothing there.</summary>
        public VisualTreeAsset Sign => _sign;

        /// <summary>What <see cref="HitEffects"/> adds to the hits.</summary>
        public StrikeStyle StrikeStyle => _strikeStyle;

        /// <summary>Meters above the heads that the camera has to show, for something that is up there.</summary>
        public float Headroom => _stone == null ? 0f : _stone.Headroom;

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
                if (_stone != null) _stone.IsVisible = value;
                if (_paper != null) _paper.IsVisible = value;
                if (_armSound != null) _armSound.IsVisible = value;
                if (_moonfall != null) _moonfall.IsVisible = value;
                if (_floorRing != null) _floorRing.IsVisible = value;
            }
        }

        /// <summary>The player's own choice: 0 leaves only a faint light, 1 is all of it.</summary>
        public float FlashShare
        {
            set
            {
                if (_fire != null) _fire.FlashShare = value;
                if (_arcs != null) _arcs.FlashShare = value;
                if (_stone != null) _stone.FlashShare = value;
                if (_armSound != null) _armSound.FlashShare = value;
                if (_moonfall != null) _moonfall.FlashShare = value;
                if (_floorRing != null) _floorRing.FlashShare = value;
            }
        }

        /// <summary>How much of the <see cref="OpeningScene"/> is left. 0 when there is none. Set it before <see cref="ShowTick"/>.</summary>
        public int OpeningTicksLeft
        {
            set
            {
                // With each shot they are somewhere else at once, so nothing may ease or step there.
                var part = OpeningScene.PartAt(value);
                if (_feet != null && part != OpeningScene.Part.None && part != OpeningScene.PartAt(_openingTicksLeft)) _body.Forget();
                _openingTicksLeft = value;
            }
        }

        /// <summary>Meters to the starting place in the opening scene.</summary>
        public float MetersToWalk => _footwork == null ? 0f : OpeningScene.MetersLeft(_openingTicksLeft, _footwork.EntranceSpeed);

        /// <summary>Meters from the floor to the eyes, for somebody who stands upright.</summary>
        public float FaceHeight { get; private set; } = UsualFaceHeight;

        /// <summary>True on the tick on which the gesture of the opening scene hits, lights or throws something.</summary>
        public bool GestureStrikes { get; private set; }

        /// <summary>Stands turned away from the opponent, as in the menu. Counts from the next <see cref="ResetTo"/> on.</summary>
        /// <param name="degrees">Clockwise, seen from above.</param>
        public void StandAside(float degrees)
        {
            _aside = degrees;
            _turnsBack = false;
        }

        /// <summary>Turns to the opponent, over the next moments.</summary>
        public void TurnBack() => _turnsBack = true;

        /// <summary>Call after each tick when both are shown, but only if <see cref="ShowBetween"/> is used.</summary>
        public void TakeTick()
        {
            _between ??= new BetweenTicks(transform);
            _between.Take();
        }

        /// <summary>For the rendered frames between two ticks.</summary>
        /// <param name="share">0 is the tick before the last, 1 the last one.</param>
        public void ShowBetween(float share)
        {
            _between?.Show(share);
            if (_lantern != null) _lantern.Chain.Share = share;
        }

        /// <summary>Back to where the last tick had the body. Call it before the next one, for both.</summary>
        public void PutBack()
        {
            _between?.PutBack();
            if (_lantern != null) _lantern.Chain.Share = 1f;
        }

        public void ResetTo(Fight fight, FighterState side)
        {
            PutBack();
            _between?.Forget();
            if (_paper != null)
            {
                _paper.ResetTo();
                HideTarget(false);
            }

            _pose = PlaceholderPoses.Stance;
            _move = null;
            _lastFrame = 0;
            _stride = 0f;
            if (_turnsBack) _aside = 0f;
            _facing = Aside(FacingOf(side));
            _place = GroundSpace.ToWorld(side.Position);
            _isThrown = false;
            _isBlownAway = false;
            _carried.Stop();
            _catch.Stop();
            _struckWith = null;
            _throws = false;
            _setback = 0f;
            _standsBack = 0f;
            _shift = Vector3.zero;
            _hop = Vector3.zero;
            _openingTicksLeft = 0;
            FollowGesture();
            _lift = 0f;
            LeapLift = 0f;
            Climb = 0f;
            NeedsRoom = false;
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
            if (_stone != null) _stone.ResetTo(side);
            if (_armSound != null) _armSound.Forget();
            if (_moonfall != null) _moonfall.Forget();
            if (_sounds != null) _sounds.BeginRound();
            if (_floorRing != null) _floorRing.Forget();
            if (_face != null) _face.Forget();
            PlaceShadow();
            _storeLight = StoreLightOf(side);
            ShowPower(side);
        }

        /// <summary>Online a wrong guess was put right, so the fighter is somewhere else than they were shown. They get there within some
        /// ticks instead of jumping. Call it before <see cref="ShowTick"/>.</summary>
        public void Soften(GroundPosition hop)
        {
            _hop = (_hop + GroundSpace.ToWorld(hop)) * HopLeftPerTick;

            // So far off they were thrown or passed by. Gliding there would look worse than the jump.
            if (_hop.sqrMagnitude > FarthestHop * FarthestHop) _hop = Vector3.zero;
        }

        public void ShowTick(Fight fight, FighterState side)
        {
            var before = transform.position;
            if (_paper != null) _paper.Unfold();
            // In slow motion combat waits on every other tick. The view goes on by half a frame on those, or a fall would be
            // seen at half the frame rate. It runs ahead and not behind, or it would skip a piece when the slow motion ends.
            _pace = fight.IsSlow ? 0.5f : 1f;
            FollowGesture();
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

            BeginCatch(fight, side);
            _body.TickShock(_pace, fight.HitStop > CalmHitStop && side.HitBy != null);
            ShowBody(fight, side, Vector3.Distance(before, transform.position));
            if (_face != null) _face.Tick(LookOf(side), _pace);
            LeapLift = side.LeapHeight * GroundSpace.MetersPerUnit;
            NeedsRoom = GoesAround(side);
            Climb = LeapLift > 0f || NeedsRoom ? Mathf.Max(0f, _body.Middle.y - UsualHips) : 0f;
            Vector3? other = Target == null ? null : Target._body.Middle;
            if (_lantern != null) _lantern.Tick(fight, side, _shownFrame, other);
            if (_gestureTick < NoGesture) ShowGesture();
            if (_fire != null) _fire.Tick(fight, side, _lantern.Place, _lantern.IsOut, other);
            if (_arcs != null) _arcs.Tick(fight, side, _shownFrame, other);
            if (_stone != null) _stone.Tick(fight, side, _shownFrame, _body.PointOf(_limb));
            PlaceShadow();
            ShowAfterimages(fight, side, before);
            ShowPower(side);
            MeasureSetback(side.Action);
        }

        /// <summary>What the fighter puts on the other body. Call on each tick after both are shown, or it would trail behind.</summary>
        public void ShowOnTarget(Fight fight, FighterState side)
        {
            StrikeTarget(fight, side);
            MeetFloor(fight, side);
            if (_catch.IsOn && _target != null && _target._struckWith != null)
                _body.MeetWithPalm(_target.StrikePoint, _catch.Grip);
            if (_armSound != null) _armSound.Tick(fight, side, _shownFrame, _catch, _body, _gestureTick);
            if (_moonfall != null) _moonfall.Tick(fight, side, _shownFrame, _pace, _finisher.StandOff, _body);
            if (_floorRing != null) _floorRing.Tick(fight, side, StrikePoint);
            if (_paper == null) return;

            if (_gestureTick < NoGesture) _paper.Unfurl(_gestureTick, GestureStrikes, _body.transform.forward);
            _paper.Tick(fight, side, _shownFrame, _target == null ? null : _target._body);
            HideTarget(_paper.HoldsTarget);
        }

        /// <summary>Sends the shock of a blow through the other body, from where it lands and the way the limb goes. The clip only
        /// knows roughly how such a blow is taken, and the same for every body.</summary>
        private void StrikeTarget(Fight fight, FighterState side)
        {
            var point = StrikePoint;
            var way = point - _strikeBefore;
            _strikeBefore = point;
            // In the freeze the limb stands still, and a new blow can already land on its first tick.
            if (way.sqrMagnitude > LeastStep * LeastStep) _strikeWay = way;
            if (_target == null || _target._flinches == null || !_target._flinches.HasBegun) return;

            var other = side.Opponent;
            if (other.HitBy == null || other.Action is FighterAction.Caught) return;

            var ahead = _target.transform.position - transform.position;
            ahead.y = 0f;
            var direction = (ahead.normalized * (1f - LimbShare) + _strikeWay.normalized * LimbShare).normalized;
            // A foot that comes down on somebody, or a hand that pulls back, still drives them away.
            if (Vector3.Dot(direction, ahead) <= 0f) direction = ahead.normalized;
            for (var i = 0; i < fight.Events.Count; i++)
            {
                if (!fight.Events[i].IsByBomb || fight.Events[i].By != side) continue;
                point = BombPoint;
                direction = ahead.normalized;
            }

            _target._body.TakeBlow(point, direction, ForceOf(fight.HitStop, other.Action == FighterAction.BlockStun));
        }

        /// <summary>A body has weight: on the landing the head and the arms jump off the floor and settle. The clips do not know it.</summary>
        private void MeetFloor(Fight fight, FighterState side)
        {
            if (!fight.HasNewFrames || side.Action != FighterAction.Down) return;

            var lands = FallPath.LandTickOf(side);
            var head = _body.JointOf(BodyJoint.Head);
            if (!side.JustReached(lands) || head == null) return;

            var under = new Vector3(head.position.x, 0f, head.position.z);
            _body.TakeBlow(under, Vector3.up, lands == FallPath.KnockoutLandTick ? SunkFloorForce : ThrownFloorForce);
        }

        /// <summary>The freeze of a hit says how hard it was, also for a row of hits and for a knockout.</summary>
        internal static float ForceOf(int freeze, bool isGuarded)
        {
            var force = Mathf.Min(GreatestForce, Mathf.LerpUnclamped(
                LightForce, 1f, Mathf.Max(0f, freeze - LightFreeze) / (HeavyFreeze - LightFreeze)));
            return isGuarded ? force * GuardedForce : force;
        }

        /// <summary>Draws an afterimage and a flame once, so the first ones of a fight come without a pause.</summary>
        public void Rehearse()
        {
            if (_afterimages != null) _afterimages.Leave();
            if (_fire != null) _fire.Rehearse();
            if (_arcs != null) _arcs.Rehearse();
            if (_stone != null) _stone.Rehearse();
            if (_paper != null) _paper.Rehearse();
            if (_moonfall != null) _moonfall.Rehearse();
            if (_floorRing != null) _floorRing.Rehearse();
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
            if (_reactions != null) _flinches = new ReactionPlayer(
                _reactions, _footwork != null && _footwork.PlantsFeet, _footwork != null ? _footwork.Guard : null);

            var clips = _captured.SelectMany(captured => captured.OwnClips);
            if (_footwork != null) clips = clips.Concat(_footwork.Clips);
            if (_finisher != null) clips = clips.Concat(_finisher.Clips);
            if (_reactions != null) clips = clips.Concat(_reactions.Clips);
            var head = _body.JointOf(BodyJoint.Head);
            if (head != null) FaceHeight = head.position.y - transform.position.y + EyesAboveJoint;
            _body.Prepare(clips);
            _isPrepared = true;
            LearnToHang();
        }

        /// <summary>The other one's finisher and grabs can bring clips for this body.</summary>
        private void LearnToHang()
        {
            if (!_isPrepared) return;

            _body.Unlearn();
            if (VictimClip != null) _body.Learn(VictimClip);
            if (_target == null) return;

            foreach (var captured in _target._captured)
                foreach (var clip in captured.TargetClips) _body.Learn(clip);
        }

        /// <summary>Whoever is inside a packet of paper is not drawn, and moves on all the same.</summary>
        private void HideTarget(bool isHidden)
        {
            if (_target == null || !_target._isPrepared || _target._isHidden == isHidden) return;

            _target._isHidden = isHidden;
            foreach (var part in _target._renderers) part.forceRenderingOff = isHidden;
        }

        private AnimationClip VictimClip => _target == null || _target._finisher == null ? null : _target._finisher.Victim;

        /// <summary>Counts from the strike of the gesture. A tick can be left out online, but the strike never is.</summary>
        private void FollowGesture()
        {
            var last = _gestureTick;
            _gestureTick = _footwork == null || _openingTicksLeft == 0
                ? NoGesture : OpeningScene.GestureTick(_openingTicksLeft, _footwork.EntranceSpeed) - _footwork.GestureStrike;
            GestureStrikes = last < 0 && _gestureTick >= 0 && _gestureTick < NoGesture;
        }

        /// <summary>What a fighter's own power does with it. Call it before those effects take their tick.</summary>
        private void ShowGesture()
        {
            if (_fire != null) _fire.Kindle(_gestureTick, _body.PointOf(StrikeLimb.LeftHand), transform.position);
            if (_arcs != null && GestureStrikes) _arcs.Discharge(_body.PointOf(StrikeLimb.LeftHand), _body.PointOf(StrikeLimb.RightHand));
            if (_stone != null && GestureStrikes) _stone.Stamp();
        }

        /// <summary>The body is dark until the gesture lights it.</summary>
        private float LitByGesture(float light)
        {
            if (_gestureTick >= NoGesture) return light;

            var rises = Mathf.Clamp01((_gestureTick + 1f) / GestureLightTicks);
            return rises * Mathf.Max(light, 1f - OpeningScene.Smooth((_gestureTick - GestureLightHolds) / GestureLightFades));
        }

        private void ShowBody(Fight fight, FighterState side, float moved)
        {
            var action = side.Action;
            if (_footwork != null) _pose.OpenHands = Mathf.Max(_pose.OpenHands, _footwork.OpenHands);
            if (IsReacting(side))
            {
                _catch.Stop();
                if (TryHoldStrike(fight, side)) return;

                _struckWith = null;
                _feet?.Interrupt();
                _finale?.Stop();
                if (_carried.IsOn)
                {
                    _body.Apply(_pose, _flinches.Carried(side, fight.HitStop, _carried, _shownFrame, _pace), NothingNear);
                    return;
                }

                if (_flinches != null && _flinches.TryTick(
                        side, fight.HitStop, _shownFrame, _droppedFrom > LeastDrop, _wasCaught ? VictimClip : null,
                        VictimOf(side), out var moment))
                    _body.Apply(
                        _pose, moment,
                        side.Action is FighterAction.Down or FighterAction.Airborne or FighterAction.Caught
                            ? NothingNear : SurfaceOf(side));
                else _body.Apply(_pose, ReactionEaseTicks);
                return;
            }

            _flinches?.Stop();
            _struckWith = null;
            var isCatching = _catch.TryTick(side, fight.HitStop > 0, moved > LeastStep, _pace, out var catching);
            if (isCatching)
            {
                _feet?.Settle();
                _body.Apply(_pose, catching, SurfaceOf(side));
                return;
            }

            if (_openingTicksLeft > 0 && _feet != null && _feet.TryOpen(_openingTicksLeft, out var opening))
            {
                _body.Apply(_pose, opening, NothingNear);
                return;
            }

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
            _struckWith = captured;
            if (captured == null) _body.Apply(_pose);
            else if (captured.Grab != null && Throws(side)) _body.Apply(_pose, ThrowFrameOf(captured, rest, side));
            else _body.Apply(_pose, FrameOf(captured, rest, side));
        }

        private void BeginCatch(Fight fight, FighterState side)
        {
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var happened = fight.Events[i];
                if (happened.Kind != CombatEventKind.HitCaught || happened.By != side) continue;

                _catching = CapturedFor(happened.Move.Id);
                if (_catching == null || _catching.Catch == null) continue;

                _catch.Start(_catching.Catch);
                _limb = _catching.LimbOr(_limb);
                _pose.OpenHands = 1f;
            }
        }

        /// <summary>A strike that was caught stays out for the freeze, against the palm that holds it.</summary>
        private bool TryHoldStrike(Fight fight, FighterState side)
        {
            if (_struckWith == null || fight.HitStop == 0 || side.Action != FighterAction.HitStun ||
                side.HitBy.Effect != MoveEffect.Catch) return false;

            var distance = side.Position.DistanceTo(side.Opponent.Position) * GroundSpace.MetersPerUnit;
            var surface = CatchPlayer.StrikeStopsAt(distance);
            var stepBack = Mathf.Clamp(
                _struckWith.Reach - surface, 0f, Mathf.Max(LeastCaughtStepBack, _struckWith.MostStepBack));
            var clip = _struckWith.Grab != null ? _struckWith.Grab.Miss : _struckWith.Clip;
            _body.Apply(_pose, new CapturedFrame(
                new ClipMoment(clip, _struckWith.HitTime, 0f, 0, false, StrikeFeet(null)), default, false, 1f, stepBack, surface));
            return true;
        }

        /// <summary>What the move that hit this side has made for it. Mostly nothing.</summary>
        private Reactions.Flinch VictimOf(FighterState side)
        {
            if (_target == null || side.HitBy == null) return default;

            var captured = _target.CapturedFor(side.HitBy.Id);
            if (captured == null) return default;

            return side.Action switch
            {
                FighterAction.HitStun => captured.VictimFor(IsHeavy(side.Opponent)),
                FighterAction.Airborne => captured.Flying,
                FighterAction.Down when FallPath.IsThrownDown(side) => captured.Thrown,
                // The last blow of a round lands like any other. Only what comes after it is different.
                FighterAction.Down when !side.GetsUp && !side.FellFromAir => captured.VictimFor(IsHeavy(side.Opponent)),
                _ => default,
            };
        }

        /// <summary>Whether a heavy stored hit goes back, or just did.</summary>
        internal static bool IsHeavy(FighterState side) =>
            side.Data.Store != null && side.Returned >= side.Data.Store.Most * HeavyStoreShare;

        private FaceLook LookOf(FighterState side)
        {
            if (_catch.IsOn) return _catching.CatchFace.At(_catch.Ticks);
            if (side.Action == FighterAction.Down) return _face.Lying;
            if (IsReacting(side)) return _face.Hurt;
            if (side.Action == FighterAction.Finisher) return _finisher == null ? default : _finisher.Face.At(_shownFrame);
            if (side.Action != FighterAction.Attack) return default;

            var captured = CapturedFor(side.Move.Id);
            return captured == null ? default : captured.FaceFor(IsHeavy(side)).At(_shownFrame);
        }

        private CapturedMove CapturedFor(string moveId)
        {
            foreach (var captured in _captured)
                if (captured.MoveId == moveId) return captured;
            return null;
        }

        /// <summary>Whether the other one hangs in the hands of this side's grab. A dummy never does, so there it looks like a miss.</summary>
        private static bool Throws(FighterState side) => side.Action == FighterAction.Attack && side.HasHitCleanly &&
            GrabThrow.Holds(side.Opponent) && side.Opponent.HitBy == side.Move;

        /// <summary>From the grip on both bodies go by the ticks since then, so it does not matter how late it came.</summary>
        private CapturedFrame ThrowFrameOf(CapturedMove captured, in ClipMoment rest, FighterState side)
        {
            var starts = !_throws;
            _throws = true;
            var grab = captured.Grab;
            var grippedOn = side.Frame - side.Opponent.Frame;
            var ticks = _shownFrame - grippedOn;
            var time = TimeOf(ticks);
            var step = ticks > 0f ? time - TimeOf(Mathf.Max(0f, ticks - _pace)) : 1f / CombatClock.TicksPerSecond;
            var fadeOut = Mathf.SmoothStep(0f, 1f, (side.Move.Frames.Total - _shownFrame) / CaptureFadeOutTicks);
            return new CapturedFrame(
                new ClipMoment(captured.Clip, time, step, GripEaseTicks), rest, starts, fadeOut, 0f, NothingNear);

            float TimeOf(float since) => GrabThrow.ThrowerSeconds(
                since, side.Move.Frames.Total - grippedOn, grab.GripTime, grab.LandTime, captured.Clip.length);
        }

        private CapturedFrame FrameOf(CapturedMove captured, in ClipMoment rest, FighterState side)
        {
            var frames = side.Move.Frames;
            var frame = _shownFrame;
            var time = captured.TimeAt(frames, frame);
            var step = frame > 1f ? time - captured.TimeAt(frames, frame - _pace) : time;
            var fadeOut = Mathf.SmoothStep(0f, 1f, (frames.Total - frame) / CaptureFadeOutTicks);

            FollowSetback(captured, side);
            var surface = SurfaceOf(side) + _setback;
            // Setting off marks works from anywhere, and sound travels by itself, so nothing has to touch the target.
            var stepIn = side.Move.Effect == MoveEffect.Detonate || captured.WorksFromAfar
                ? 0f
                : Mathf.Max(0f, side.Move.Hit.Box.Reach * GroundSpace.MetersPerUnit + _setback - captured.Reach);
            var stepBack = Mathf.Clamp(captured.Reach - surface, -stepIn, captured.MostStepBack);
            // Whoever starts later into a move gives way from there on, and not all at once.
            var skipped = _firstFrame - 1;
            var gone = frame <= frames.FirstActiveFrame
                ? Mathf.Min(1f, (frame - skipped) / ((frames.FirstActiveFrame - skipped) * captured.InPlaceAt))
                // Stays there until the limb is folded away, then returns.
                : Mathf.Min(1f, (frames.Total - frame) / (frames.Recovery * ReturnShare));
            return new CapturedFrame(
                new ClipMoment(
                    ClipOf(captured, side, frame), time, step,
                    frames.FirstActiveFrame / CaptureEaseShare, false, StrikeFeet(side.Move)),
                rest, _moveStarts, fadeOut,
                stepBack * Mathf.SmoothStep(0f, 1f, gone), surface);
        }

        /// <summary>Up to the hit. After it the body reels, and the limb must not go along.</summary>
        private void FollowSetback(CapturedMove captured, FighterState side)
        {
            if (_moveStarts) _setback = 0f;
            if (_shownFrame > side.Move.Frames.FirstActiveFrame) return;

            var follows = _target != null && captured.Grab == null && side.Move.Effect != MoveEffect.Finisher &&
                side.Move.Hit.Box.Bottom >= TrunkHeight &&
                side.Opponent.Action is not (FighterAction.Airborne or FighterAction.Down or FighterAction.Caught);
            var setback = follows ? _target._standsBack : 0f;
            _setback = _moveStarts ? setback : Mathf.Lerp(_setback, setback, SetbackPerTick);
        }

        /// <summary>How far head and chest are behind the usual place, seen from the opponent. Only from how they stand: whoever reels does so
        /// in a clip that is made for the blow, and leans into it.</summary>
        private void MeasureSetback(FighterAction action)
        {
            if (action is not (FighterAction.Idle or FighterAction.Guard or FighterAction.WalkForward or FighterAction.WalkBack)) return;

            var head = _body.JointOf(BodyJoint.Head);
            var chest = _body.JointOf(BodyJoint.Chest);
            if (head == null || chest == null) return;

            var ahead = Mathf.Max(
                transform.InverseTransformPoint(head.position).z, transform.InverseTransformPoint(chest.position).z);
            _standsBack = Mathf.Clamp(-ahead - UsualSetback, 0f, MostSetback);
        }

        private static AnimationClip ClipOf(CapturedMove captured, FighterState side, float frame)
        {
            if (captured.Grab != null) return captured.Grab.Miss;

            var frames = side.Move.Frames;
            var hasMissed = !side.HasHitCleanly && frame > frames.Startup + frames.Active;
            return hasMissed && captured.MissedClip != null ? captured.MissedClip : captured.ClipFor(IsHeavy(side));
        }

        /// <summary>Whoever plants the feet does so in a strike as well: the clip lifts them, and combat only moves the body.</summary>
        private FootRule StrikeFeet(MoveData move)
        {
            if (_footwork == null || !_footwork.PlantsFeet) return FootRule.Free;
            return _footwork.OpensFinisherUnplanted && move != null && move.Effect == MoveEffect.Finisher
                ? FootRule.Free
                : FootRule.Steps;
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
                _seams.Show(LitByGesture(side.Power / (float)side.Data.MaxPower));
                return;
            }

            _storeLight = Mathf.MoveTowards(_storeLight, StoreLightOf(side), StoreGlidePerTick);
            _seams.Show(LitByGesture(_storeLight));
        }

        /// <summary>A fighter who stores hits wears the stored one as light. In the finisher it leaves to become the moon.</summary>
        private float StoreLightOf(FighterState side)
        {
            var store = side.Data.Store;
            if (store == null) return 0f;
            if (side.Action != FighterAction.Finisher)
                return side.Stored == 0 ? 0f : Mathf.Lerp(FaintestStore, 1f, side.Stored / (float)store.Most);

            return _moonfall == null ? 0f : Moonfall.CollarAt(_shownFrame);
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

            // The clip has turned around already, so on the screen nothing turns.
            if (ThrowsBehind(fight, side)) _facing = Quaternion.AngleAxis(180f, Vector3.up) * _facing;
            var wanted = Aside(FacingOf(side));
            if (HeavesOver(side))
            {
                if (fight.HasAdvanced) _facing = TurnedUnder(_facing, wanted, side.Opponent.Frame);
                return;
            }

            var passes = PassesOpponent(fight, side);
            if (passes) _body.LetGoOfFloor();
            var most = passes ? 180f
                : GrabThrow.Holds(side) || ThrowArc.WasThrown(side) ? Quaternion.Angle(_facing, wanted) * TurnShareWhileRising(side)
                : MostTurnPerTick;
            _facing = Quaternion.RotateTowards(_facing, wanted, most);
        }

        /// <summary>Whoever was thrown over a shoulder lies with their back to the thrower. They come around over the whole way up,
        /// because a quick turn would sweep them across the floor.</summary>
        /// <returns>The part of the turn still left that belongs to this tick.</returns>
        private static float TurnShareWhileRising(FighterState side)
        {
            var before = TurnedWhileRising(side, side.Frame - 1);
            return before >= 1f ? 1f : (TurnedWhileRising(side, side.Frame) - before) / (1f - before);
        }

        private static float TurnedWhileRising(FighterState side, int frame) =>
            Mathf.SmoothStep(0f, 1f, FallPath.RiseAt(frame, side.StunTicks));

        /// <summary>Whether the opponent flies over this side on a chain. In combat they are behind it at once.</summary>
        private static bool HeavesOver(FighterState side) => side.Action == FighterAction.Attack && side.HasHitCleanly &&
            side.Opponent.HitBy == side.Move && ThrowArc.Carries(side.Opponent);

        /// <summary>Always over the left, so that the chain comes to lie on the right shoulder.</summary>
        private static Quaternion TurnedUnder(Quaternion facing, Quaternion wanted, int frame)
        {
            var before = ThrowArc.TurnedAt(frame - 1);
            if (before >= 1f) return wanted;

            var left = Mathf.Repeat(facing.eulerAngles.y - wanted.eulerAngles.y, 360f);
            var share = (ThrowArc.TurnedAt(frame) - before) / (1f - before);
            return Quaternion.AngleAxis(-left * share, Vector3.up) * facing;
        }

        /// <summary>In a fight this changes nothing, not even the last digit.</summary>
        private Quaternion Aside(Quaternion facing) =>
            _aside == 0f ? facing : Quaternion.AngleAxis(_aside, Vector3.up) * facing;

        private static bool PassesOpponent(Fight fight, FighterState side) => Lands(fight, side, MoveEffect.PassThrough);

        /// <summary>True on the tick on which a grab takes hold that ends behind the thrower.</summary>
        private bool ThrowsBehind(Fight fight, FighterState side)
        {
            if (!Lands(fight, side, MoveEffect.Grab) || !Throws(side) || side.Move.PullTo >= 0) return false;

            var captured = CapturedFor(side.Move.Id);
            return captured != null && captured.Grab != null;
        }

        private static bool Lands(Fight fight, FighterState side, MoveEffect effect)
        {
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var hit = fight.Events[i];
                if (hit.Kind == CombatEventKind.HitLanded && hit.By == side && hit.Move.Effect == effect) return true;
            }

            return false;
        }

        private void Place(Fight fight, FighterState side)
        {
            var last = _place;
            _place = GroundSpace.ToWorld(side.Position);
            var position = fight.IsSlow && fight.HasAdvanced ? Vector3.Lerp(last, _place, 0.5f) : _place;
            position += ShiftOf(fight, side, last);
            if (_openingTicksLeft > 0) position -= _facing * Vector3.forward * MetersToWalk;
            FollowThrow(side, last);
            FollowBlow(side, last);
            if (_isThrown) position = ThrowArc.At(_thrownFrom, _place, _shownFrame);
            if (ThrowArc.WasThrown(side))
                position += (_place - _thrownFrom).normalized * ThrowArc.FartherBy(_shownFrame, TurnedWhileRising(side, side.Frame));
            if (_isBlownAway) position = Vector3.Lerp(_thrownFrom, _place, FlightShare(_shownFrame));
            FollowLift(fight, side);
            position += Vector3.up * Lift;
            FollowHands(side);
            if (_carried.IsOn)
            {
                position = _carried.At(_shownFrame, _place, out _facing);
                _lift = position.y;
                Lift = _lift;
            }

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

            transform.SetPositionAndRotation(position + _hop, facing);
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

        /// <summary>With no room behind the one who throws, combat takes both a step away from the edge at once. Here it takes
        /// as long as the throw.</summary>
        private Vector3 ShiftOf(Fight fight, FighterState side, Vector3 last)
        {
            if (ThrowsBehind(fight, side))
            {
                _shift = last - _place;
                _shiftTicks = 0f;
            }
            else if (fight.HitStop == 0)
            {
                _shiftTicks += _pace;
            }

            return _shiftTicks >= GrabThrow.LandTick
                ? Vector3.zero
                : _shift * (1f - Mathf.SmoothStep(0f, 1f, _shiftTicks / GrabThrow.LandTick));
        }

        /// <summary>Takes the body along with the hands that hold it, until it gets up.</summary>
        private void FollowHands(FighterState side)
        {
            if (_flinches == null || !GrabThrow.Holds(side) || FallPath.RiseAt(side.Frame, side.StunTicks) > 0f)
            {
                _carried.Stop();
                _carriedFrame = 0;
                return;
            }

            // Whoever gets up and is grabbed on the same tick is thrown anew.
            if (side.JustReached(0) && (!_carried.IsOn || _carriedFrame > 0))
            {
                _carried.Stop();
                var captured = Target == null ? null : Target.CapturedFor(side.HitBy.Id);
                if (captured != null && captured.Grab != null)
                    _carried.Start(captured.Grab, transform.position, transform.rotation);
            }

            _carriedFrame = side.Frame;
            if (!_carried.IsOn) return;

            if (Throws(side.Opponent))
            {
                var thrower = Target.transform;
                var isBehind = side.HitBy.PullTo < 0;
                _carried.Follow(
                    thrower.position, isBehind ? Quaternion.AngleAxis(180f, Vector3.up) * thrower.rotation : thrower.rotation);
            }

            _carried.Tick(_pace);
        }

        /// <summary>Combat puts somebody who is thrown over a shoulder on the other side at once.</summary>
        private void FollowThrow(FighterState side, Vector3 last)
        {
            if (side.Action != FighterAction.Down || side.Frame >= ThrowArc.Ticks || GrabThrow.Holds(side)) _isThrown = false;
            else if (side.JustReached(0) && !_isThrown && side.HitBy?.PullTo < 0 && Vector3.Distance(last, _place) > LeastThrow)
            {
                _isThrown = true;
                _thrownFrom = last;
            }
        }

        /// <summary>Combat has somebody who is blown away at the end of the way after a few ticks. Here it takes the whole flight.</summary>
        private void FollowBlow(FighterState side, Vector3 last)
        {
            if (!FallPath.IsBlownAway(side) || side.Frame >= FallPath.LandTick) _isBlownAway = false;
            else if (side.JustReached(0) && !_isBlownAway)
            {
                _isBlownAway = true;
                _thrownFrom = last;
            }
        }

        /// <summary>Fastest at first, for the air slows them down.</summary>
        private static float FlightShare(float frame)
        {
            var left = 1f - Mathf.Clamp01(frame / FallPath.LandTick);
            return 1f - left * left;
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
            if (_moveStarts)
            {
                _poseBeforeMove = _pose;
                _firstFrame = side.Frame;
                _throws = false;
            }

            _move = side.Move;
            _lastFrame = side.Frame;

            var poses = PlaceholderPoses.StrikeFor(_move.Id);
            var captured = CapturedFor(_move.Id);
            _limb = captured != null && captured.IsMirrored ? OtherSideOf(poses.Limb) : poses.Limb;
            if (captured != null) _limb = captured.LimbOr(_limb);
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
                if (_finisher.HasLimbs) _limb = _finisher.LimbAt(finisher, frame);
                _pose = PlaceholderPoses.Stance;
                _pose.OpenHands = _finisher.OpenHandsAt(_shownFrame);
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
                finisher, frame, away.magnitude, _finisher != null ? _finisher.StandOff : 0f,
                _finisher != null ? _finisher.StepBackAfter : FinisherPath.UsualStepBack);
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
                // Paper folds and leaves wind behind. Images of a body that is out of sight would give her away, and on the last kick
                // they would lie over her. In front of the moon a body has to be one clear outline.
                if (_paper != null || _moonfall != null) return;

                var progress = FinisherPath.DashProgress(side.Data.Finisher, side.Frame);
                var isFast = progress > 0f && progress < 1f || (GoesAround(side) && StrikesNow(side.Data.Finisher, side.Frame));
                if (isFast && fight.HasAdvanced && side.Frame % TicksPerAfterimage == 0) _afterimages.Leave();
                return;
            }

            if (side.LeapHeight > 0 && fight.HasAdvanced && IsNear(side.Frame, side.Move.Frames.FirstActiveFrame) &&
                side.Frame % TicksPerAfterimage == 0)
            {
                _afterimages.Leave();
                return;
            }

            if (PassesOpponent(fight, side)) _afterimages.LeaveAlong(before, transform.position, PassAfterimages);
            else if (side.Action is FighterAction.DashForward or FighterAction.DashBack && fight.HasAdvanced &&
                side.Frame % TicksPerDashImage == 0)
                _afterimages.Leave();
        }

        private bool GoesAround(FighterState side) =>
            side.Action == FighterAction.Finisher && _finisher != null && _finisher.PassesTarget;

        private static bool StrikesNow(FinisherData finisher, int frame)
        {
            if (IsNear(frame, finisher.BurstFrame)) return true;
            for (var strike = 0; strike < finisher.Strikes; strike++)
                if (IsNear(frame, finisher.FirstStrike + strike * finisher.StrikeGap)) return true;
            return false;
        }

        private static bool IsNear(int frame, int hit) => frame >= hit - ImageLeadTicks && frame <= hit + ImageAfterTicks;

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
