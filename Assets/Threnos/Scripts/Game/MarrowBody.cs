using System;
using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Marrow's model, bent to reach the same poses as the placeholder. It reads the shape of the skeleton once,
    /// standing with arms out and palms down, and turns each bone from there.
    /// </summary>
    internal sealed class MarrowBody : FighterBody
    {
        private const float FistReach = 0.07f;
        private const float ForearmDepth = 0.05f;

        /// <summary>From the bones of the hand to the skin of the palm, in meters.</summary>
        private const float PalmDepth = 0.03f;
        private const float FootReach = 0.07f;
        private const float ShoulderDepth = 0.14f;
        private const float MostHipDrop = 0.12f;

        /// <summary>The same while a blow drives the body along, and how much of the way down it goes in one tick. Knees that give way are
        /// right there, a body that drops like a stone is not.</summary>
        private const float MostHipDropInABlow = 0.07f;
        private const float DropShare = 0.35f;
        private const float FlatFootHeight = 0.09f;
        private const float BallOfFootLength = 0.12f;
        private const float FootLeavesGround = 0.24f;

        /// <summary>The ball of a standing foot is at most this far above where it rests, in meters.</summary>
        private const float LiftedBall = 0.012f;

        /// <summary>The same while a blow is taken. Those clips stand less carefully, and nobody reels on one foot in the air.</summary>
        private const float LiftedBallInABlow = 0.045f;
        private const float FootFollowsShin = 0.42f;
        private const float ForearmRoll = 60f;
        private const float HandRoll = 30f;
        private const float RollFrom = 0.75f;
        private const float RollTo = 0.97f;
        private const float FingerCurl = 86f;
        private const float RelaxedFinger = 6f;
        private const float StraightElbowHang = 0.05f;

        /// <summary>Higher than this the left ankle belongs to a kick. Below, it is the front foot of the stance.</summary>
        private const float RaisedFoot = 0.35f;

        /// <summary>Its place among the finger bones: three for each finger, and it is the second finger.</summary>
        private const int MiddleKnuckle = 3;

        /// <summary>From the joint of the head.</summary>
        private static readonly Vector3 Forehead = new Vector3(0f, 0.1f, 0.12f);

        [Serializable]
        private struct Limb
        {
            public Transform Upper;
            public Transform Lower;
            public Transform End;
        }

        [SerializeField, Tooltip("On the object clips are made for: the parent of the hips.")]
        private Animator _animator;
        [SerializeField] private Transform _hips;
        [SerializeField] private Transform _spine;
        [SerializeField] private Transform _chest;
        [SerializeField] private Transform _neck;
        [SerializeField] private Transform _head;
        [SerializeField] private Limb _leftArm;
        [SerializeField] private Limb _rightArm;
        [SerializeField] private Limb _leftLeg;
        [SerializeField] private Limb _rightLeg;
        [SerializeField] private Transform _leftToes;
        [SerializeField] private Transform _rightToes;
        [SerializeField, Tooltip("Three bones for each finger, knuckle first.")] private Transform[] _leftFingers;
        [SerializeField] private Transform[] _rightFingers;
        [SerializeField, Tooltip("Knuckle first.")] private Transform[] _leftThumb;
        [SerializeField] private Transform[] _rightThumb;
        [SerializeField, Tooltip("From the head down.")] private Transform[] _braid;
        [SerializeField, Tooltip("Every bone a clip moves: all but fingers and braid. Hips first.")]
        private Transform[] _clipBones;
        [SerializeField, Tooltip("Optional. Cloth and things that hang from the body.")]
        private LooseParts _hanging;
        [SerializeField, Tooltip("Optional. Stone on the right shoulder and hand.")] private StoneArm _stone;
        [SerializeField, Tooltip("Meters from the right wrist to the end of the fist. A stone hand is bigger.")]
        private float _rightFistReach = FistReach;
        [SerializeField, Tooltip("Optional. Bones that sit elsewhere than in the clips, like the arms of a wider body.")]
        private Transform[] _ownPlaces;
        [SerializeField, Tooltip("1 is a usual fighter. A blow moves a heavier one less.")] private float _heft = 1f;

        private RestBone _hipsRest;
        private RestBone _spineRest;
        private RestBone _chestRest;
        private RestBone _neckRest;
        private RestBone _headRest;
        private RestLimb _leftArmRest;
        private RestLimb _rightArmRest;
        private RestLimb _leftLegRest;
        private RestLimb _rightLegRest;
        private Curl[] _curls;
        private Fold[] _thumbFolds;
        private Quaternion[] _braidRest;
        private Vector3[] _braidAxis;
        private BraidSwing _swing;
        private Quaternion[] _clipBoneRest;
        private Vector3[] _ownPlaceRest;
        private Snapshot _posed;
        private ClipPlayer _player;
        private AnimationClip _clip;
        private bool _hasShown;
        private Carryover _carryover;
        private bool _changes;
        private float _liftedBall = LiftedBall;
        private float _drop;
        private readonly FootPlanter _planter = new FootPlanter();
        private readonly BodyWeight _weight = new BodyWeight();
        private readonly ImpactShock _shock = new ImpactShock();
        private readonly Vector3[] _jointPlaces = new Vector3[ImpactShock.Parts];
        private Transform[] _shockBones;
        private Quaternion _leftToesRest;
        private Quaternion _rightToesRest;
        private float _ballHeight;
        private Vector3 _shownLeftBall;
        private Vector3 _shownRightBall;
        private Vector3 _shownShift;

        /// <summary>The part of it that is not from a blow. A blow goes on through every change of clip.</summary>
        private Vector3 _shownWeight;
        private Vector3 _lastPlace;
        private Quaternion _shownLeftAnkle;
        private Quaternion _shownRightAnkle;
        private Quaternion _leftAnkleCarry = Quaternion.identity;
        private Quaternion _rightAnkleCarry = Quaternion.identity;
        private float _easeShare;
        private int _easeTicks;
        private int _easeTicksLeft;

        public override Vector3 PointOf(StrikeLimb limb) => limb switch
        {
            StrikeLimb.LeftHand => Beyond(_leftArm, FistReach),
            StrikeLimb.RightHand => Beyond(_rightArm, _rightFistReach),
            StrikeLimb.LeftElbow => _leftArm.Lower.position,
            StrikeLimb.RightElbow => _rightArm.Lower.position,
            StrikeLimb.RightKnee => _rightLeg.Lower.position,
            StrikeLimb.LeftFoot => Beyond(_leftLeg, FootReach),
            StrikeLimb.Head => _head.position + transform.TransformDirection(Forehead),
            StrikeLimb.RightShoulder => _rightArm.Upper.position + transform.forward * ShoulderDepth,
            _ => Beyond(_rightLeg, FootReach),
        };

        public override Transform JointOf(BodyJoint joint) => joint switch
        {
            BodyJoint.Hips => _hips,
            BodyJoint.Chest => _chest,
            BodyJoint.Neck => _neck,
            BodyJoint.Head => _head,
            BodyJoint.LeftUpperArm => _leftArm.Upper,
            BodyJoint.LeftLowerArm => _leftArm.Lower,
            BodyJoint.LeftHand => _leftArm.End,
            BodyJoint.RightUpperArm => _rightArm.Upper,
            BodyJoint.RightLowerArm => _rightArm.Lower,
            BodyJoint.RightHand => _rightArm.End,
            BodyJoint.LeftUpperLeg => _leftLeg.Upper,
            BodyJoint.LeftLowerLeg => _leftLeg.Lower,
            BodyJoint.LeftFoot => _leftLeg.End,
            BodyJoint.RightUpperLeg => _rightLeg.Upper,
            BodyJoint.RightLowerLeg => _rightLeg.Lower,
            BodyJoint.RightFoot => _rightLeg.End,
            _ => throw new ArgumentOutOfRangeException(nameof(joint), joint, null),
        };

        public override void Forget()
        {
            _hasShown = false;
            _easeTicksLeft = 0;
            _planter.Forget();
            _weight.Forget();
            _shownShift = Vector3.zero;
            _shownWeight = Vector3.zero;
            _carryover.Forget();
            _shock.Forget();
        }

        public override Vector3 Middle => _hips.position;

        public override void Prepare(IEnumerable<AnimationClip> clips) => _player = new ClipPlayer(_animator, clips);

        public override void Learn(AnimationClip clip) => _player.Add(clip);

        public override void Unlearn() => _player.RemoveAdded();

        public override void Apply(in PlaceholderPose pose, int easeTicks = PoseEaseTicks)
        {
            var shift = _shownWeight;
            LetGoOfFloor();
            ChangeTo(null, easeTicks, shift: shift);
            Pose(pose);
            if (_changes)
            {
                _carryover.Measure();
                _carryover.MeasureSpeed();
            }

            Ease();
            GiveWay(Vector3.zero);
            Finish();
        }

        public override void Apply(in PlaceholderPose pose, in ClipMoment moment, float surface)
        {
            if (moment.Feet != FootRule.Free)
            {
                ApplyPlanted(moment);
            }
            else
            {
                var shift = _shownWeight;
                LetGoOfFloor();
                ChangeTo(moment.Clip, moment.EaseTicks, moment.Starts, shift);
                Sample(moment);
                Ease();
                GiveWay(Vector3.zero);
            }

            StopAt(surface);
            BendHands(pose.OpenHands);
            Finish();
        }

        public override void Apply(in PlaceholderPose pose, in CapturedFrame captured)
        {
            var plants = captured.Moment.Feet != FootRule.Free;
            _liftedBall = LiftedBall;
            var (shownLeft, shownRight) = plants ? ShownFeet() : default;
            // A strike brings its own weight along. What was left of the last steps goes with the change of clip.
            _weight.Forget();
            if (!plants) _planter.Forget();
            ChangeTo(captured.Moment.Clip, captured.Moment.EaseTicks, captured.Starts, _shownWeight);
            if (captured.Rest.Clip != null) Show(captured.Rest.Clip, captured.Rest.Time);
            else Pose(pose);
            _posed.Take();
            Sample(captured.Moment);
            _hips.position -= transform.forward * captured.StepBack;
            _posed.BlendIn(1f - captured.FadeOut);
            if (plants)
            {
                var feet = new ClipFeet(this);
                Ease();
                // The clip of a strike does not know that combat moves the body, nor that it gives way.
                var place = transform.position - transform.forward * captured.StepBack;
                var carried = _planter.IsOn ? place - _lastPlace : Vector3.zero;
                StandOnFloor(captured.Moment.Feet, shownLeft, shownRight, feet, carried);
                _lastPlace = place;
            }
            else
            {
                Ease();
                GiveWay(Vector3.zero);
            }

            StopAt(captured.Surface, plants);
            if (transform.InverseTransformPoint(_leftLeg.End.position).y > RaisedFoot)
                StopFootAt(_leftLeg, _leftLegRest, _leftToes, captured.Surface, plants);
            BendHands(pose.OpenHands);
            Finish();
        }

        /// <summary>Like any clip, but the feet stay on the floor where they stand, and the hips have weight.</summary>
        private void ApplyPlanted(in ClipMoment moment)
        {
            _liftedBall = moment.Feet is FootRule.Holds or FootRule.Catches ? LiftedBallInABlow : LiftedBall;
            var (shownLeft, shownRight) = ShownFeet();
            _weight.Tick(_planter.IsOn ? transform.position - _lastPlace : Vector3.zero);

            // The weight is added again below, so it must not also count as a difference between two clips.
            ChangeTo(moment.Clip, moment.EaseTicks, moment.Starts);
            Sample(moment);
            var feet = new ClipFeet(this);
            Ease();
            StandOnFloor(moment.Feet, shownLeft, shownRight, feet);
            _lastPlace = transform.position;
        }

        /// <summary>Where the feet were on the last tick. The body was moved since, and took the bones along.</summary>
        private (FootPlanter.Stand Left, FootPlanter.Stand Right) ShownFeet()
        {
            var left = StandOf(_leftToes, _leftToesRest);
            var right = StandOf(_rightToes, _rightToesRest);
            _shownLeftAnkle = _leftLeg.End.rotation;
            _shownRightAnkle = _rightLeg.End.rotation;
            return _hasShown
                ? (new FootPlanter.Stand(_shownLeftBall, left.Turn, left.IsDown),
                    new FootPlanter.Stand(_shownRightBall, right.Turn, right.IsDown))
                : (left, right);
        }

        /// <summary>Takes the legs to where the feet belong on the floor, after everything else is shown.</summary>
        private void StandOnFloor(
            FootRule rule, in FootPlanter.Stand shownLeft, in FootPlanter.Stand shownRight, in ClipFeet clip,
            Vector3 carried = default)
        {
            if (_changes)
            {
                _planter.Take(shownLeft, shownRight, clip.LeftStand, clip.RightStand);
                _leftAnkleCarry = TiltLeft(_shownLeftAnkle, shownLeft, clip.LeftStand, clip.Left);
                _rightAnkleCarry = TiltLeft(_shownRightAnkle, shownRight, clip.RightStand, clip.Right);
            }

            _planter.Tick(rule, clip.LeftStand, clip.RightStand, carried);

            GiveWay(_weight.Shift);
            var leftAnkle = clip.Left.AnkleWith(
                _planter.Of(0), Quaternion.Slerp(Quaternion.identity, _leftAnkleCarry, _easeShare), out var leftTurn);
            var rightAnkle = clip.Right.AnkleWith(
                _planter.Of(1), Quaternion.Slerp(Quaternion.identity, _rightAnkleCarry, _easeShare), out var rightTurn);
            var isInABlow = rule is FootRule.Holds or FootRule.Catches;
            var drop = Mathf.Clamp(
                Mathf.Max(LacksHeight(_leftLegRest, leftAnkle), LacksHeight(_rightLegRest, rightAnkle)), 0f,
                isInABlow ? MostHipDropInABlow : MostHipDrop);
            _drop = isInABlow ? Mathf.Lerp(_drop, drop, DropShare) : drop;
            _hips.position += Vector3.down * _drop;
            Stand(_leftLeg, _leftToes, leftAnkle, leftTurn, clip.Left);
            Stand(_rightLeg, _rightToes, rightAnkle, rightTurn, clip.Right);
        }

        /// <summary>Moves the hips by their own weight, and by what is left of a blow.</summary>
        private void GiveWay(Vector3 weight)
        {
            var before = _hips.localPosition;
            _hips.position += weight;
            _shownWeight = _hips.localPosition - before;
            _hips.position += _shock.Shift;
            _shownShift = _hips.localPosition - before;
        }

        /// <summary>
        /// How a foot was tilted when a new clip starts, apart from where its toes point, which the planter knows. Without
        /// it a foot that is still in the air would snap flat.
        /// </summary>
        private static Quaternion TiltLeft(
            Quaternion shownAnkle, in FootPlanter.Stand shown, in FootPlanter.Stand clip, in ClipFoot foot) =>
            shownAnkle * Quaternion.Inverse(
                Quaternion.AngleAxis(Mathf.DeltaAngle(clip.Turn, shown.Turn), Vector3.up) * foot.AnkleTurn);

        /// <summary>What goes on top of every clip, once hands and feet are in their places.</summary>
        private void Finish()
        {
            _carryover.Remember(_shownShift);
            for (var i = 0; _shock.IsOn && i < _shockBones.Length; i++)
                _shockBones[i].rotation = Turning.By(_shock.TurnOf((ImpactShock.Part)i)) * _shockBones[i].rotation;
            SwingLooseParts();
            _shownLeftBall = _leftToes.position;
            _shownRightBall = _rightToes.position;
        }

        public override void TakeBlow(Vector3 point, Vector3 direction, float force)
        {
            for (var i = 0; i < _shockBones.Length; i++) _jointPlaces[i] = _shockBones[i].position;
            _shock.Strike(point, direction, force / _heft, _jointPlaces);
        }

        public override void TickShock(float pace, bool rings) => _shock.Tick(pace, rings);

        public override void LetGoOfFloor()
        {
            _drop = 0f;
            _planter.Forget();
            _weight.Forget();
            _shownShift = Vector3.zero;
            _shownWeight = Vector3.zero;
        }

        private FootPlanter.Stand StandOf(Transform toes, Quaternion rest)
        {
            var forward = toes.rotation * Quaternion.Inverse(rest) * Vector3.forward;
            return new FootPlanter.Stand(
                toes.position, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg,
                toes.position.y - transform.position.y < _ballHeight + _liftedBall);
        }

        /// <summary>How far the hips have to come down for a leg to reach its foot.</summary>
        private static float LacksHeight(in RestLimb leg, Vector3 ankle)
        {
            var hip = leg.Bones.Upper.position;
            var across = new Vector2(hip.x - ankle.x, hip.z - ankle.z).sqrMagnitude;
            var reach = (leg.UpperLength + leg.LowerLength) * 0.998f;
            return hip.y - ankle.y - Mathf.Sqrt(Mathf.Max(0f, reach * reach - across));
        }

        /// <summary>Bends the knee and turns the thigh by just as much as the foot needs, so the clip's own look stays.</summary>
        private static void Stand(in Limb leg, Transform toes, Vector3 ankle, Quaternion turn, in ClipFoot foot)
        {
            var hip = leg.Upper.position;
            var toHip = hip - leg.Lower.position;
            var toFoot = leg.End.position - leg.Lower.position;
            float upper = toHip.magnitude, lower = toFoot.magnitude;
            var length = Mathf.Clamp(
                Vector3.Distance(hip, ankle), Mathf.Abs(upper - lower) + 0.05f, (upper + lower) * 0.9995f);
            var wanted = Mathf.Acos(Mathf.Clamp(
                (upper * upper + lower * lower - length * length) / (2f * upper * lower), -1f, 1f)) * Mathf.Rad2Deg;
            var axis = Vector3.Cross(toHip, toFoot);
            if (axis.sqrMagnitude > 1e-8f)
                leg.Lower.rotation = Quaternion.AngleAxis(wanted - Vector3.Angle(toHip, toFoot), axis) * leg.Lower.rotation;
            leg.Upper.rotation = Quaternion.FromToRotation(leg.End.position - hip, ankle - hip) * leg.Upper.rotation;
            leg.End.rotation = turn * foot.AnkleTurn;
            toes.rotation = turn * foot.ToesTurn;
        }

        /// <summary>Both feet as the clip that shows now has them.</summary>
        private readonly struct ClipFeet
        {
            public ClipFeet(MarrowBody body)
            {
                Left = new ClipFoot(body._leftLeg.End, body._leftToes);
                Right = new ClipFoot(body._rightLeg.End, body._rightToes);
                LeftStand = body.StandOf(body._leftToes, body._leftToesRest);
                RightStand = body.StandOf(body._rightToes, body._rightToesRest);
            }

            public ClipFoot Left { get; }
            public ClipFoot Right { get; }
            public FootPlanter.Stand LeftStand { get; }
            public FootPlanter.Stand RightStand { get; }
        }

        /// <summary>Where a clip has a foot, before anything else is added to it.</summary>
        private readonly struct ClipFoot
        {
            private readonly Vector3 _ankle;
            private readonly Vector3 _ball;

            public ClipFoot(Transform ankle, Transform toes)
            {
                _ankle = ankle.position;
                _ball = toes.position;
                AnkleTurn = ankle.rotation;
                ToesTurn = toes.rotation;
            }

            public Quaternion AnkleTurn { get; }
            public Quaternion ToesTurn { get; }

            public Vector3 AnkleWith(in FootPlanter.Change change, Quaternion tilt, out Quaternion turn)
            {
                turn = tilt * Quaternion.AngleAxis(change.Turn, Vector3.up);
                return _ball + change.Way + turn * (_ankle - _ball);
            }
        }

        public override void MeetWithPalm(Vector3 point, float amount)
        {
            var hand = _leftArm.End;
            var wrist = hand.position;
            var palm = (wrist + _leftFingers[MiddleKnuckle].position) / 2f + transform.forward * PalmDepth;
            var elbow = _leftArm.Lower.position - (_leftArm.Upper.position + wrist) / 2f;
            var hang = transform.TransformDirection(Vector3.left + Vector3.down) * StraightElbowHang;
            var handTurn = hand.rotation;
            BendLimb(_leftArm, wrist + (point - palm) * amount, elbow + hang);
            hand.rotation = handTurn;
        }

        /// <summary>Remembers how the body looks when it goes from one clip to another, or to poses.</summary>
        /// <param name="clip">Null for poses.</param>
        /// <param name="again">Whether the same clip starts over.</param>
        /// <param name="shift">What the hips were shifted by and do not get again.</param>
        private void ChangeTo(AnimationClip clip, int easeTicks, bool again = false, Vector3 shift = default)
        {
            _changes = _hasShown && (again || clip != _clip);
            if (_changes)
            {
                _carryover.Take(shift);
                _easeTicks = easeTicks;
                _easeTicksLeft = easeTicks;
            }

            _clip = clip;
            _hasShown = true;
        }

        private void Sample(in ClipMoment moment)
        {
            if (_changes)
            {
                // Compare with the moment before, so the body already moves on the first tick.
                Show(moment.Clip, moment.Time - moment.Step);
                _carryover.Measure();
            }

            Show(moment.Clip, moment.Time);
            if (_changes) _carryover.MeasureSpeed();
        }

        private void Show(AnimationClip clip, float seconds)
        {
            _player.Show(clip, seconds);
            // Every clip also writes where the bones sit, and it knows only the shared skeleton.
            for (var i = 0; i < _ownPlaces.Length; i++) _ownPlaces[i].localPosition = _ownPlaceRest[i];
        }

        /// <summary>
        /// Lets go of the remembered look over a few ticks instead of jumping. The new clip plays at full speed under
        /// it from the start. Blending from a frozen look would stop the body for a moment, which looks like a stutter.
        /// </summary>
        private void Ease()
        {
            _easeShare = 0f;
            if (_easeTicksLeft == 0) return;
            _easeShare = Mathf.SmoothStep(0f, 1f, _easeTicksLeft / (_easeTicks + 1f));
            _carryover.Add(_easeShare, _easeTicks - _easeTicksLeft + 1, _easeTicks + 1);
            _easeTicksLeft--;
        }

        private void StopAt(float surface, bool keepsKnee = false)
        {
            StopFootAt(_rightLeg, _rightLegRest, _rightToes, surface, keepsKnee);
            StopFistAt(_leftArm, FistReach, Vector3.left, surface);
            StopFistAt(_rightArm, _rightFistReach, Vector3.right, surface);
        }

        private void Pose(in PlaceholderPose pose)
        {
            // Poses leave shoulders and toes alone, so clear what a clip did to them.
            for (var i = 0; i < _clipBones.Length; i++) _clipBones[i].localRotation = _clipBoneRest[i];

            var turn = Quaternion.Euler(0f, pose.Turn, 0f);
            var hipTurn = turn * Quaternion.Euler(0f, pose.HipTwist, 0f);
            var lean = Quaternion.FromToRotation(Vector3.up, turn * pose.Spine.normalized);
            var chestTurn = lean * turn * Quaternion.Euler(0f, pose.ShoulderTwist, 0f);
            var hipTilt = Quaternion.Slerp(Quaternion.identity, lean, 0.35f) * hipTurn;
            var headTurn = Quaternion.Slerp(Quaternion.identity, lean, 0.25f) * turn
                * Quaternion.Euler(-pose.HeadBack, 0f, 0f);

            _hipsRest.Turn(transform, hipTilt);
            PlaceHips(turn * pose.Hips, turn * pose.LeftFoot, turn * pose.RightFoot);
            _spineRest.Turn(transform, Quaternion.Slerp(hipTilt, chestTurn, 0.5f));
            _chestRest.Turn(transform, chestTurn);
            _neckRest.Turn(transform, Quaternion.Slerp(chestTurn, headTurn, 0.5f));
            _headRest.Turn(transform, headTurn);

            var open = Mathf.Clamp01(pose.OpenHands);
            PlaceArm(_leftArmRest, turn * pose.LeftHand, turn * pose.LeftElbow, turn, open, -1f);
            PlaceArm(_rightArmRest, turn * pose.RightHand, turn * pose.RightElbow, turn, open, 1f);
            PlaceLeg(_leftLegRest, turn * pose.LeftFoot, turn * pose.LeftKnee);
            PlaceLeg(_rightLegRest, turn * pose.RightFoot, turn * pose.RightKnee);

            BendHands(open);
        }

        private void BendHands(float open)
        {
            var curl = Mathf.Lerp(FingerCurl, RelaxedFinger, open);
            var rightCurl = _stone != null ? curl * _stone.FingerShare : curl;
            for (var i = 0; i < _curls.Length; i++) _curls[i].Bend(i < _leftFingers.Length ? curl : rightCurl);
            foreach (var thumb in _thumbFolds) thumb.Close(1f - open);
        }

        /// <summary>Folds the kicking leg when the target is closer than the body could step back.</summary>
        /// <param name="keepsKnee">Whether the knee goes on pointing where the clip has it, as in a kick from the side.
        /// Otherwise it folds toward the belly.</param>
        private void StopFootAt(in Limb leg, in RestLimb rest, Transform toeBone, float surface, bool keepsKnee)
        {
            var foot = transform.InverseTransformPoint(leg.End.position);
            var toes = transform.InverseTransformPoint(toeBone.position);
            var sole = transform.InverseTransformPoint(Beyond(leg, FootReach));
            var past = Mathf.Max(sole.z, toes.z) - surface;
            if (past <= 0f) return;

            var footTurn = leg.End.rotation;
            if (keepsKnee)
            {
                var ankle = leg.End.position;
                BendLimb(leg, ankle - transform.forward * past, leg.Lower.position - (leg.Upper.position + ankle) / 2f);
                leg.End.rotation = footTurn;
                return;
            }

            var bellyWay = Quaternion.Inverse(transform.rotation) * (_hipsRest.WorldTurn * Vector3.forward);
            foot.z -= past;
            rest.Reach(transform, foot, bellyWay, out _);
            leg.End.rotation = footTurn;
        }

        /// <summary>Bends the arm when the target is closer than the fist would reach.</summary>
        private void StopFistAt(in Limb arm, float reach, Vector3 outward, float surface)
        {
            // With the forearm up, as in the guard, the wrist is nearer to the target than the knuckles.
            var knuckles = transform.InverseTransformPoint(Beyond(arm, reach)).z;
            var wristFront = transform.InverseTransformPoint(arm.End.position).z + ForearmDepth;
            var past = Mathf.Max(knuckles, wristFront) - surface;
            if (past <= 0f) return;

            var handTurn = arm.End.rotation;
            var wrist = arm.End.position;
            var elbow = arm.Lower.position - (arm.Upper.position + wrist) / 2f;
            // A straight arm has no bend to follow, so lean toward the way elbows hang.
            var hang = transform.TransformDirection(outward + Vector3.down) * StraightElbowHang;
            BendLimb(arm, wrist - transform.forward * past, elbow + hang);
            arm.End.rotation = handTurn;
        }

        /// <summary>Moves the end of a limb while each bone keeps the roll it has.</summary>
        private static void BendLimb(in Limb limb, Vector3 target, Vector3 bendToward)
        {
            var start = limb.Upper.position;
            var upperLength = Vector3.Distance(start, limb.Lower.position);
            var lowerLength = Vector3.Distance(limb.Lower.position, limb.End.position);
            var bend = TwoBoneBend.Solve(start, target, upperLength, lowerLength, bendToward);

            limb.Upper.rotation =
                Quaternion.FromToRotation(limb.Lower.position - start, bend.Joint - start) * limb.Upper.rotation;
            limb.Lower.rotation =
                Quaternion.FromToRotation(limb.End.position - limb.Lower.position, bend.End - limb.Lower.position)
                * limb.Lower.rotation;
        }

        private void Awake()
        {
            _clipBoneRest = new Quaternion[_clipBones.Length];
            _posed = new Snapshot(_hips, _clipBones);
            _carryover = new Carryover(_hips, _clipBones);
            for (var i = 0; i < _clipBones.Length; i++) _clipBoneRest[i] = _clipBones[i].localRotation;
            _ownPlaceRest = new Vector3[_ownPlaces.Length];
            for (var i = 0; i < _ownPlaces.Length; i++) _ownPlaceRest[i] = _ownPlaces[i].localPosition;

            _shockBones = new[]
            {
                _spine, _chest, _neck, _head, _leftArm.Upper, _leftArm.Lower, _rightArm.Upper, _rightArm.Lower,
            };

            _hipsRest = new RestBone(transform, _hips);
            _spineRest = new RestBone(transform, _spine);
            _chestRest = new RestBone(transform, _chest);
            _neckRest = new RestBone(transform, _neck);
            _headRest = new RestBone(transform, _head);

            _leftToesRest = Quaternion.Inverse(transform.rotation) * _leftToes.rotation;
            _rightToesRest = Quaternion.Inverse(transform.rotation) * _rightToes.rotation;
            _ballHeight = _leftToes.position.y - transform.position.y;

            // Bent elbows point back and bent knees point forward from the resting position.
            _leftArmRest = new RestLimb(transform, _leftArm, Vector3.left, Vector3.back);
            _rightArmRest = new RestLimb(transform, _rightArm, Vector3.right, Vector3.back);
            _leftLegRest = new RestLimb(transform, _leftLeg, Vector3.down, Vector3.forward);
            _rightLegRest = new RestLimb(transform, _rightLeg, Vector3.down, Vector3.forward);

            _curls = new Curl[_leftFingers.Length + _rightFingers.Length];
            for (var i = 0; i < _leftFingers.Length; i++)
                _curls[i] = new Curl(transform, _leftFingers[i], Vector3.forward);
            for (var i = 0; i < _rightFingers.Length; i++)
                _curls[_leftFingers.Length + i] = new Curl(transform, _rightFingers[i], Vector3.back);

            _thumbFolds = new Fold[_leftThumb.Length + _rightThumb.Length];
            FoldThumb(_leftThumb, Vector3.left, 0);
            FoldThumb(_rightThumb, Vector3.right, _leftThumb.Length);

            var lengths = new float[_braid.Length];
            _braidRest = new Quaternion[_braid.Length];
            _braidAxis = new Vector3[_braid.Length];
            for (var i = 0; i < _braid.Length; i++)
            {
                // The last link has no bone after it, so it is as long as the one before.
                lengths[i] = i + 1 < _braid.Length
                    ? Vector3.Distance(_braid[i].position, _braid[i + 1].position)
                    : lengths[i - 1];
                _braidRest[i] = Quaternion.Inverse(_head.rotation) * _braid[i].rotation;
                var down = i + 1 < _braid.Length ? _braid[i + 1].position - _braid[i].position : -transform.up;
                _braidAxis[i] = Quaternion.Inverse(_braid[i].rotation) * down.normalized;
            }

            _swing = new BraidSwing(lengths);
        }

        private void OnDestroy() => _player?.Dispose();

        /// <summary>Works out the closed thumb: down beside the palm, then across the curled fingers.</summary>
        /// <param name="fingers">Where the fingers point at rest.</param>
        private void FoldThumb(Transform[] thumb, Vector3 fingers, int first)
        {
            var parent = thumb[0].parent.rotation;
            for (var i = 0; i < thumb.Length; i++)
            {
                var from = i + 1 < thumb.Length ? i : i - 1;
                var open = (thumb[from + 1].position - thumb[from].position).normalized;
                var closed = i == 0
                    ? fingers * 0.75f + new Vector3(0f, -0.65f, 0.1f)
                    : fingers * (i == 1 ? 0.55f : 0.15f) + new Vector3(0f, -0.15f, -0.85f);
                var turned = Quaternion.FromToRotation(open, transform.rotation * closed) * thumb[i].rotation;
                _thumbFolds[first + i] = new Fold(thumb[i], Quaternion.Inverse(parent) * turned);
                parent = turned;
            }
        }

        private static Vector3 Beyond(in Limb limb, float distance) =>
            limb.End.position + (limb.End.position - limb.Lower.position).normalized * distance;

        /// <summary>Marrow's legs are not as long as the poses expect, so the hips sink until standing feet reach.</summary>
        private void PlaceHips(Vector3 hips, Vector3 leftFoot, Vector3 rightFoot)
        {
            _hips.position = transform.TransformPoint(hips);
            var drop = Mathf.Max(DropFor(_leftLegRest, leftFoot), DropFor(_rightLegRest, rightFoot));
            _hips.position -= transform.up * Mathf.Clamp(drop, 0f, MostHipDrop);
        }

        private float DropFor(in RestLimb leg, Vector3 foot)
        {
            if (foot.y > FootLeavesGround) return 0f;

            var hip = transform.InverseTransformPoint(leg.Bones.Upper.position);
            var across = new Vector2(hip.x - foot.x, hip.z - foot.z).sqrMagnitude;
            var reach = (leg.UpperLength + leg.LowerLength) * 0.995f;
            return hip.y - foot.y - Mathf.Sqrt(Mathf.Max(0f, reach * reach - across));
        }

        private void PlaceArm(
            in RestLimb arm, Vector3 target, Vector3 elbow, Quaternion turn, float open, float side)
        {
            var shoulder = transform.InverseTransformPoint(arm.Bones.Upper.position);
            var line = target - shoulder;
            // The pose says where the fist goes; the arm ends at the wrist.
            var wrist = target - line.normalized * FistReach;
            var stretch = arm.Reach(transform, wrist, elbow, out var lower);

            // A straight punch turns the knuckles up; a bent arm keeps the thumb toward the face.
            var roll = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RollFrom, RollTo, stretch)) * side;
            var axis = lower * arm.Along;
            var forearm = Quaternion.AngleAxis(ForearmRoll * roll, axis) * lower;
            arm.Lower.Turn(transform, forearm);

            var hand = Quaternion.AngleAxis(HandRoll * roll, axis) * forearm;
            var palmOut = turn * Quaternion.LookRotation(Vector3.up, Vector3.back)
                * Quaternion.Inverse(Quaternion.LookRotation(arm.Along, Vector3.up));
            arm.End.Turn(transform, Quaternion.Slerp(hand, palmOut, open * Mathf.Abs(roll)));
        }

        private void PlaceLeg(in RestLimb leg, Vector3 foot, Vector3 knee)
        {
            leg.Reach(transform, foot, knee, out var lower);

            var flat = Quaternion.LookRotation(new Vector3(knee.x, 0f, knee.z).normalized, Vector3.up);
            var raise = Mathf.Clamp01((foot.y - FlatFootHeight) / BallOfFootLength);
            var standing = flat * Quaternion.Euler(Mathf.Asin(raise) * Mathf.Rad2Deg * 0.6f, 0f, 0f);
            var lifted = Mathf.InverseLerp(FootLeavesGround, FootFollowsShin, foot.y);
            leg.End.Turn(transform, Quaternion.Slerp(standing, lower, Mathf.SmoothStep(0f, 1f, lifted)));
        }

        private void SwingLooseParts()
        {
            SwingBraid();
            if (_hanging != null) _hanging.Tick();
            if (_stone != null) _stone.Tick();
        }

        private void SwingBraid()
        {
            var back = _chestRest.WorldTurn * Vector3.back;
            _swing.Tick(_braid[0].position, _neck.position, back);
            for (var i = 0; i < _braid.Length; i++)
            {
                var hanging = _head.rotation * _braidRest[i];
                _braid[i].rotation =
                    Quaternion.FromToRotation(hanging * _braidAxis[i], _swing.DirectionOf(i)) * hanging;
            }
        }

        /// <summary>How the body looked at one moment: the hips' place and every clip bone's turn.</summary>
        private sealed class Snapshot
        {
            private readonly Transform _hips;
            private readonly Transform[] _bones;
            private readonly Quaternion[] _turns;
            private Vector3 _place;

            public Snapshot(Transform hips, Transform[] bones)
            {
                _hips = hips;
                _bones = bones;
                _turns = new Quaternion[bones.Length];
            }

            public void Take()
            {
                _place = _hips.localPosition;
                for (var i = 0; i < _bones.Length; i++) _turns[i] = _bones[i].localRotation;
            }

            /// <param name="amount">0 leaves the body as it is, 1 puts it back as it was.</param>
            public void BlendIn(float amount)
            {
                if (amount <= 0f) return;
                _hips.localPosition = Vector3.Lerp(_hips.localPosition, _place, amount);
                for (var i = 0; i < _bones.Length; i++)
                    _bones[i].localRotation = Quaternion.Slerp(_bones[i].localRotation, _turns[i], amount);
            }
        }

        /// <summary>A bone and how it is turned when the figure rests.</summary>
        private readonly struct RestBone
        {
            private readonly Transform _bone;
            private readonly Quaternion _rest;

            public RestBone(Transform figure, Transform bone)
            {
                _bone = bone;
                _rest = Quaternion.Inverse(figure.rotation) * bone.rotation;
            }

            /// <summary>How far the bone is turned from rest now, in the world.</summary>
            public Quaternion WorldTurn => _bone.rotation * Quaternion.Inverse(_rest);

            /// <param name="turn">How far to turn from rest, as seen by the figure.</param>
            public void Turn(Transform figure, Quaternion turn) => _bone.rotation = figure.rotation * turn * _rest;
        }

        /// <summary>A thumb joint, open at rest and closed in a fist.</summary>
        private readonly struct Fold
        {
            private readonly Transform _bone;
            private readonly Quaternion _open;
            private readonly Quaternion _closed;

            public Fold(Transform bone, Quaternion closed)
            {
                _bone = bone;
                _open = bone.localRotation;
                _closed = closed;
            }

            public void Close(float amount) => _bone.localRotation = Quaternion.Slerp(_open, _closed, amount);
        }

        /// <summary>One finger joint that only bends one way.</summary>
        private readonly struct Curl
        {
            private readonly Transform _bone;
            private readonly Quaternion _rest;
            private readonly Vector3 _axis;

            public Curl(Transform figure, Transform bone, Vector3 axis)
            {
                _bone = bone;
                _rest = bone.localRotation;
                _axis = Quaternion.Inverse(bone.rotation) * (figure.rotation * axis);
            }

            public void Bend(float degrees) => _bone.localRotation = _rest * Quaternion.AngleAxis(degrees, _axis);
        }

        /// <summary>An arm or leg with its lengths and resting directions.</summary>
        private readonly struct RestLimb
        {
            public readonly Limb Bones;
            public readonly RestBone Upper;
            public readonly RestBone Lower;
            public readonly RestBone End;
            public readonly float UpperLength;
            public readonly float LowerLength;
            public readonly Vector3 Along;
            private readonly Quaternion _toRest;

            public RestLimb(Transform figure, Limb bones, Vector3 along, Vector3 bend)
            {
                Bones = bones;
                Upper = new RestBone(figure, bones.Upper);
                Lower = new RestBone(figure, bones.Lower);
                End = new RestBone(figure, bones.End);
                UpperLength = Vector3.Distance(bones.Upper.position, bones.Lower.position);
                LowerLength = Vector3.Distance(bones.Lower.position, bones.End.position);
                Along = along;
                _toRest = Quaternion.Inverse(Quaternion.LookRotation(along, Vector3.Cross(along, bend)));
            }

            /// <summary>Turns both bones so the limb ends at the target, or as close as it can get.</summary>
            /// <param name="lowerTurn">How far the lower bone turned from rest.</param>
            /// <returns>How stretched the limb is; 1 is straight.</returns>
            public float Reach(Transform figure, Vector3 target, Vector3 bendToward, out Quaternion lowerTurn)
            {
                var start = figure.InverseTransformPoint(Bones.Upper.position);
                var bend = TwoBoneBend.Solve(start, target, UpperLength, LowerLength, bendToward);

                Upper.Turn(figure, Quaternion.LookRotation(bend.Joint - start, bend.Across) * _toRest);
                lowerTurn = Quaternion.LookRotation(bend.End - bend.Joint, bend.Across) * _toRest;
                Lower.Turn(figure, lowerTurn);
                return Vector3.Distance(start, bend.End) / (UpperLength + LowerLength);
            }
        }
    }
}
