using System;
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
        private const float FootReach = 0.07f;
        private const float MostHipDrop = 0.12f;
        private const float FlatFootHeight = 0.09f;
        private const float BallOfFootLength = 0.12f;
        private const float FootLeavesGround = 0.24f;
        private const float FootFollowsShin = 0.42f;
        private const float ForearmRoll = 60f;
        private const float HandRoll = 30f;
        private const float RollFrom = 0.75f;
        private const float RollTo = 0.97f;
        private const float FingerCurl = 86f;
        private const float RelaxedFinger = 6f;
        private const int CaptureEaseTicks = 5;

        [Serializable]
        private struct Limb
        {
            public Transform Upper;
            public Transform Lower;
            public Transform End;
        }

        [SerializeField, Tooltip("The object clips are made for: the parent of the hips.")] private Transform _rig;
        [SerializeField] private Transform _hips;
        [SerializeField] private Transform _spine;
        [SerializeField] private Transform _chest;
        [SerializeField] private Transform _neck;
        [SerializeField] private Transform _head;
        [SerializeField] private Limb _leftArm;
        [SerializeField] private Limb _rightArm;
        [SerializeField] private Limb _leftLeg;
        [SerializeField] private Limb _rightLeg;
        [SerializeField] private Transform _rightToes;
        [SerializeField, Tooltip("Three bones for each finger, knuckle first.")] private Transform[] _leftFingers;
        [SerializeField] private Transform[] _rightFingers;
        [SerializeField, Tooltip("Knuckle first.")] private Transform[] _leftThumb;
        [SerializeField] private Transform[] _rightThumb;
        [SerializeField, Tooltip("From the head down.")] private Transform[] _braid;
        [SerializeField, Tooltip("Every bone a clip moves: all but fingers and braid. Hips first.")]
        private Transform[] _clipBones;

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
        private Quaternion[] _blendTurns;
        private Vector3 _blendHips;
        private int _easeTicksLeft;

        public override Vector3 PointOf(StrikeLimb limb) => limb switch
        {
            StrikeLimb.LeftHand => Beyond(_leftArm, FistReach),
            StrikeLimb.RightHand => Beyond(_rightArm, FistReach),
            StrikeLimb.LeftElbow => _leftArm.Lower.position,
            StrikeLimb.RightKnee => _rightLeg.Lower.position,
            _ => Beyond(_rightLeg, FootReach),
        };

        public override void Apply(in PlaceholderPose pose)
        {
            Pose(pose);
            if (_easeTicksLeft > 0)
            {
                // A special can cut a captured move short. Ease out of it instead of jumping.
                var left = _easeTicksLeft-- / (CaptureEaseTicks + 1f);
                BlendTowardSaved(left);
            }

            SwingBraid();
        }

        public override void Apply(in PlaceholderPose pose, in CapturedFrame captured)
        {
            Pose(pose);
            Save();
            captured.Clip.SampleAnimation(_rig.gameObject, captured.Time);
            BlendTowardSaved(1f - captured.Weight);
            _hips.position -= transform.forward * captured.StepBack;
            StopFootAt(captured.Surface);
            BendHands(pose.OpenHands);
            Save();
            _easeTicksLeft = CaptureEaseTicks;
            SwingBraid();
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
            var headTurn = Quaternion.Slerp(Quaternion.identity, lean, 0.25f) * turn;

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
            foreach (var finger in _curls) finger.Bend(curl);
            foreach (var thumb in _thumbFolds) thumb.Close(1f - open);
        }

        private void Save()
        {
            _blendHips = _hips.localPosition;
            for (var i = 0; i < _clipBones.Length; i++) _blendTurns[i] = _clipBones[i].localRotation;
        }

        private void BlendTowardSaved(float amount)
        {
            _hips.localPosition = Vector3.Lerp(_hips.localPosition, _blendHips, amount);
            for (var i = 0; i < _clipBones.Length; i++)
                _clipBones[i].localRotation = Quaternion.Slerp(_clipBones[i].localRotation, _blendTurns[i], amount);
        }

        /// <summary>Folds the kicking leg when the target is closer than the body could step back.</summary>
        private void StopFootAt(float surface)
        {
            var foot = transform.InverseTransformPoint(_rightLeg.End.position);
            var toes = transform.InverseTransformPoint(_rightToes.position);
            var sole = transform.InverseTransformPoint(PointOf(StrikeLimb.RightFoot));
            var past = Mathf.Max(sole.z, toes.z) - surface;
            if (past <= 0f) return;

            var footTurn = _rightLeg.End.rotation;
            var bellyWay = Quaternion.Inverse(transform.rotation) * (_hipsRest.WorldTurn * Vector3.forward);
            foot.z -= past;
            _rightLegRest.Reach(transform, foot, bellyWay, out _);
            _rightLeg.End.rotation = footTurn;
        }

        private void Awake()
        {
            _clipBoneRest = new Quaternion[_clipBones.Length];
            _blendTurns = new Quaternion[_clipBones.Length];
            for (var i = 0; i < _clipBones.Length; i++) _clipBoneRest[i] = _clipBones[i].localRotation;

            _hipsRest = new RestBone(transform, _hips);
            _spineRest = new RestBone(transform, _spine);
            _chestRest = new RestBone(transform, _chest);
            _neckRest = new RestBone(transform, _neck);
            _headRest = new RestBone(transform, _head);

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
                var line = target - start;
                var full = UpperLength + LowerLength;
                var length = Mathf.Clamp(line.magnitude, Mathf.Abs(UpperLength - LowerLength) + 0.05f, full - 0.001f);
                var direction = line.normalized;
                var side = Vector3.ProjectOnPlane(bendToward, direction).normalized;
                var across = Vector3.Cross(direction, side);

                // Law of cosines: how far along the line the joint sits, and how far out to the side.
                var along = (length * length + UpperLength * UpperLength - LowerLength * LowerLength) / (2f * length);
                var outward = Mathf.Sqrt(Mathf.Max(0f, UpperLength * UpperLength - along * along));
                var joint = start + direction * along + side * outward;
                var end = start + direction * length;

                Upper.Turn(figure, Quaternion.LookRotation(joint - start, across) * _toRest);
                lowerTurn = Quaternion.LookRotation(end - joint, across) * _toRest;
                Lower.Turn(figure, lowerTurn);
                return length / full;
            }
        }
    }
}
