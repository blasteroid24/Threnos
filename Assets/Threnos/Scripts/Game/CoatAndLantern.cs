using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Tamsin's coat tail and lantern. No clip moves their bones, so this swings them after the body has its pose.
    /// The tail is five strips from the front of the left leg, around it, to the back. It reads the shape of the
    /// skeleton once, standing with arms out.
    /// </summary>
    internal sealed class CoatAndLantern : MonoBehaviour
    {
        private const int PointsPerStrip = HangingStrips.PointsPerStrip;
        private const float CoatThighRadius = 0.098f;
        private const float CoatShinRadius = 0.088f;
        private const float CoatFootRadius = 0.06f;
        private const float CoatTrunkRadius = 0.13f;
        private const float LanternThighRadius = 0.088f;
        private const float LanternShinRadius = 0.07f;

        /// <summary>The left thigh with the coat over it.</summary>
        private const float LanternCoatRadius = 0.13f;
        private const float BeltRadius = 0.085f;
        private const float BeltHalfWidth = 0.06f;
        private const float BeltHeight = 0.14f;

        /// <summary>The coat lies on the thigh, so it follows it more than the hips.</summary>
        private const float ThighShare = 0.65f;
        private const float CarriedShare = 0.65f;
        private const float JumpDistance = 0.5f;
        private const float JumpAngle = 60f;

        /// <summary>Turns a strip about its own length toward its neighbors, so the row stays a coat and not planks.</summary>
        private const float UpperTwistShare = 0.6f;
        private const float LowerTwistShare = 0.7f;
        private const float MostTwist = 52f;
        private const int TicksToSettle = 60;

        [Serializable]
        private struct Strip
        {
            public Transform Upper;
            public Transform Lower;
            [Tooltip("Where the strip ends at rest, as seen by the figure.")] public Vector3 End;
        }

        [Serializable]
        private struct Leg
        {
            public Transform Thigh;
            public Transform Shin;
            public Transform Foot;
            public Transform Toes;
        }

        [SerializeField] private Transform _hips;
        [SerializeField] private Transform _spine;
        [SerializeField] private Transform _neck;
        [SerializeField] private Leg _leftLeg;
        [SerializeField] private Leg _rightLeg;
        [SerializeField, Tooltip("Front to back.")] private Strip[] _tail;
        [SerializeField] private Strip _lantern;
        [SerializeField] private HangingStrips.Tuning _tailTuning;
        [SerializeField] private HangingStrips.Tuning _lanternTuning;
        [SerializeField, Tooltip("The way out of the body for the lantern, as seen by the hips.")]
        private Vector3 _lanternOutward;

        private readonly BodyCapsule[] _tailBody = new BodyCapsule[6];
        private readonly BodyCapsule[] _lanternBody = new BodyCapsule[4];
        private Hanging _coat;
        private Hanging _light;
        private Vector3[] _tailOutward;
        private Quaternion _hipsRest;
        private Quaternion _thighRest;
        private Vector3 _hipsPlace;
        private Quaternion _hipsTurn;
        private bool _started;

        /// <summary>Call once per combat tick, when the body has its pose.</summary>
        public void Tick()
        {
            var hipsTurn = _hips.rotation * _hipsRest;
            var thighTurn = _leftLeg.Thigh.rotation * _thighRest;
            FillBodies(hipsTurn);
            _light.Outward[0] = hipsTurn * _lanternOutward;
            for (var i = 0; i < _tail.Length; i++) _coat.Outward[i] = thighTurn * _tailOutward[i];
            _coat.Hold(hipsTurn, thighTurn, ThighShare);
            _light.Hold(hipsTurn, hipsTurn, 0f);

            if (!_started)
            {
                _started = true;
                _coat.Strips.Place(_coat.Shape);
                _light.Strips.Place(_light.Shape);
                for (var i = 0; i < TicksToSettle; i++) Swing();
            }
            else
            {
                CarryAlong(hipsTurn);
                Swing();
            }

            _hipsPlace = _hips.position;
            _hipsTurn = hipsTurn;
            _coat.TurnBones(hipsTurn);
            _light.TurnBones(hipsTurn);
        }

        private void Awake()
        {
            var toFigure = Quaternion.Inverse(transform.rotation);
            _hipsRest = Quaternion.Inverse(toFigure * _hips.rotation);
            _thighRest = Quaternion.Inverse(toFigure * _leftLeg.Thigh.rotation);
            _coat = new Hanging(transform, _tail, _tailTuning);
            _light = new Hanging(transform, new[] { _lantern }, _lanternTuning);

            var thigh = transform.InverseTransformPoint(_leftLeg.Thigh.position);
            var along = transform.InverseTransformPoint(_leftLeg.Shin.position) - thigh;
            _tailOutward = new Vector3[_tail.Length];
            for (var i = 0; i < _tail.Length; i++)
                _tailOutward[i] = Vector3.ProjectOnPlane(_tail[i].End - thigh, along).normalized;
        }

        /// <summary>Partly in normal play, so the coat trails, and fully when the fighter is placed elsewhere at once.</summary>
        private void CarryAlong(Quaternion hipsTurn)
        {
            var turn = hipsTurn * Quaternion.Inverse(_hipsTurn);
            var jumps = (_hips.position - _hipsPlace).sqrMagnitude > JumpDistance * JumpDistance
                || Quaternion.Angle(_hipsTurn, hipsTurn) > JumpAngle;
            var share = jumps ? 1f : CarriedShare;
            _coat.Strips.Carry(_hipsPlace, _hips.position, turn, share);
            _light.Strips.Carry(_hipsPlace, _hips.position, turn, share);
        }

        private void Swing()
        {
            var floor = transform.position.y;
            _coat.Strips.Tick(_coat.Shape, _coat.Outward, _tailBody, floor);
            _light.Strips.Tick(_light.Shape, _light.Outward, _lanternBody, floor);
        }

        private void FillBodies(Quaternion hipsTurn)
        {
            var leftHip = _leftLeg.Thigh.position;
            var leftKnee = _leftLeg.Shin.position;
            var leftAnkle = _leftLeg.Foot.position;
            var rightHip = _rightLeg.Thigh.position;
            var rightKnee = _rightLeg.Shin.position;
            var rightAnkle = _rightLeg.Foot.position;

            _tailBody[0] = new BodyCapsule(leftHip, leftKnee, CoatThighRadius, true);
            _tailBody[1] = new BodyCapsule(leftKnee, leftAnkle, CoatShinRadius, true);
            _tailBody[2] = new BodyCapsule(leftAnkle, _leftLeg.Toes.position, CoatFootRadius, true);
            _tailBody[3] = new BodyCapsule(rightHip, rightKnee, CoatThighRadius);
            _tailBody[4] = new BodyCapsule(rightKnee, rightAnkle, CoatShinRadius);
            _tailBody[5] = new BodyCapsule(_spine.position, _neck.position, CoatTrunkRadius);

            var belt = _hips.position + hipsTurn * (Vector3.right * BeltHalfWidth);
            _lanternBody[0] = new BodyCapsule(rightHip, rightKnee, LanternThighRadius);
            _lanternBody[1] = new BodyCapsule(rightKnee, rightAnkle, LanternShinRadius);
            _lanternBody[2] = new BodyCapsule(leftHip, leftKnee, LanternCoatRadius);
            _lanternBody[3] = new BodyCapsule(belt, belt + hipsTurn * (Vector3.up * BeltHeight), BeltRadius);
        }

        /// <summary>Strips with the bones they turn.</summary>
        private sealed class Hanging
        {
            public readonly HangingStrips Strips;
            public readonly Vector3[] Shape;
            public readonly Vector3[] Outward;
            private readonly Strip[] _bones;
            private readonly Vector3[] _rest;
            private readonly Quaternion[] _upperRest;
            private readonly Quaternion[] _lowerRest;
            private readonly Quaternion[] _turns;

            public Hanging(Transform figure, Strip[] bones, HangingStrips.Tuning tuning)
            {
                _bones = bones;
                _rest = new Vector3[bones.Length * PointsPerStrip];
                _upperRest = new Quaternion[bones.Length];
                _lowerRest = new Quaternion[bones.Length];
                _turns = new Quaternion[bones.Length];
                Outward = new Vector3[bones.Length];
                var toFigure = Quaternion.Inverse(figure.rotation);
                for (var i = 0; i < bones.Length; i++)
                {
                    _rest[i * PointsPerStrip] = figure.InverseTransformPoint(bones[i].Upper.position);
                    _rest[i * PointsPerStrip + 1] = figure.InverseTransformPoint(bones[i].Lower.position);
                    _rest[i * PointsPerStrip + 2] = bones[i].End;
                    _upperRest[i] = toFigure * bones[i].Upper.rotation;
                    _lowerRest[i] = toFigure * bones[i].Lower.rotation;
                }

                Shape = new Vector3[_rest.Length];
                Strips = new HangingStrips(_rest, tuning);
            }

            /// <summary>Works out where the strips would be if they were stiff.</summary>
            public void Hold(Quaternion hipsTurn, Quaternion legTurn, float legShare)
            {
                for (var i = 0; i < Shape.Length; i++)
                {
                    if (i % PointsPerStrip == 0)
                    {
                        Shape[i] = _bones[i / PointsPerStrip].Upper.position;
                        continue;
                    }

                    var link = _rest[i] - _rest[i - 1];
                    var way = Vector3.Lerp(hipsTurn * link, legTurn * link, legShare).normalized;
                    Shape[i] = Shape[i - 1] + way * link.magnitude;
                }
            }

            public void TurnBones(Quaternion hipsTurn)
            {
                for (var i = 0; i < _turns.Length; i++) _turns[i] = hipsTurn;
                TurnLinks(1, UpperTwistShare);
                for (var i = 0; i < _turns.Length; i++) _bones[i].Upper.rotation = _turns[i] * _upperRest[i];
                TurnLinks(2, LowerTwistShare);
                for (var i = 0; i < _turns.Length; i++) _bones[i].Lower.rotation = _turns[i] * _lowerRest[i];
            }

            private void TurnLinks(int point, float twistShare)
            {
                for (var i = 0; i < _turns.Length; i++)
                {
                    var end = i * PointsPerStrip + point;
                    var way = (Strips.PointOf(i, point) - Strips.PointOf(i, point - 1)).normalized;
                    var turn = Quaternion.FromToRotation(_turns[i] * (_rest[end] - _rest[end - 1]), way) * _turns[i];
                    _turns[i] = Quaternion.AngleAxis(TwistOf(i, point, turn, way) * twistShare, way) * turn;
                }
            }

            private float TwistOf(int strip, int point, Quaternion turn, Vector3 way)
            {
                var first = Mathf.Max(0, strip - 1);
                var last = Mathf.Min(_turns.Length - 1, strip + 1);
                if (first == last) return 0f;

                var across = _rest[last * PointsPerStrip + point] - _rest[first * PointsPerStrip + point];
                var now = Vector3.ProjectOnPlane(turn * across, way);
                var wanted = Vector3.ProjectOnPlane(Strips.PointOf(last, point) - Strips.PointOf(first, point), way);
                return Mathf.Clamp(Vector3.SignedAngle(now, wanted, way), -MostTwist, MostTwist);
            }
        }
    }
}
