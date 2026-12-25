using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Isolde's iron plates. They float beside the shins and one shoulder without touching them. A raised knee or a crouch
    /// would go through them, so they slide out of the way at once and come back softly.
    /// </summary>
    internal sealed class MagnetPlates : LooseParts
    {
        private const float OwnThighRadius = 0.112f;
        private const float OwnShinRadius = 0.08f;
        private const float OwnFootRadius = 0.062f;
        private const float OwnToesRadius = 0.06f;
        private const float OtherThighRadius = 0.092f;
        private const float OtherShinRadius = 0.08f;
        private const float OtherFootRadius = 0.062f;
        private const float UpperArmRadius = 0.068f;
        private const float LowerArmRadius = 0.06f;
        private const float HeadRadius = 0.105f;
        private const float TrunkRadius = 0.135f;
        private const float FloorGap = 0.012f;

        /// <summary>How much of the way aside is left after a tick.</summary>
        private const float KeptPerTick = 0.8f;

        [Serializable]
        private struct Leg
        {
            public Transform Thigh;
            public Transform Shin;
            public Transform Foot;
            public Transform Toes;
            [Tooltip("The tip of the toes, as seen by the toes.")] public Vector3 Tip;
            [Tooltip("Front, outer, inner.")] public Plate[] Plates;
        }

        [Serializable]
        private struct Plate
        {
            public Transform Bone;
            [Tooltip("Its outline, as seen by its bone.")] public Vector3[] Points;
        }

        [SerializeField] private Transform _spine;
        [SerializeField] private Transform _neck;
        [SerializeField] private Transform _head;
        [SerializeField, Tooltip("The top of the head, as seen by the head.")] private Vector3 _crown;
        [SerializeField] private Transform _upperArm;
        [SerializeField] private Transform _lowerArm;
        [SerializeField] private Transform _hand;
        [SerializeField] private Plate _shoulderPlate;
        [SerializeField] private Leg _leftLeg;
        [SerializeField] private Leg _rightLeg;

        private readonly BodyCapsule[] _byTheLeg = new BodyCapsule[7];
        private readonly BodyCapsule[] _byTheShoulder = new BodyCapsule[4];
        private Floating[] _left;
        private Floating[] _right;
        private Floating _shoulder;
        private Transform[] _joints;

        /// <summary>How many plates float around each shin.</summary>
        public int PerLeg => _leftLeg.Plates.Length;

        /// <summary>All of them: the left shin, the right shin, then the shoulder.</summary>
        public int Count => PerLeg * 2 + 1;

        /// <summary>How far a plate is moved aside now, in meters.</summary>
        internal float MostAside { get; private set; }

        /// <summary>One of the places on the outline of a plate, in the world.</summary>
        /// <param name="share">0 to 1, picks which one.</param>
        public Vector3 EdgeOf(bool left, int plate, float share)
        {
            var part = (left ? _leftLeg : _rightLeg).Plates[plate];
            return part.Bone.TransformPoint(part.Points[Mathf.Min(part.Points.Length - 1, (int)(share * part.Points.Length))]);
        }

        /// <summary>The middle of a plate, in the world.</summary>
        /// <param name="plate">0 to <see cref="Count"/> - 1.</param>
        public Vector3 CenterOf(int plate) => At(plate).Center;

        public Vector3 FootOf(bool left) => (left ? _leftLeg : _rightLeg).Foot.position;

        public Vector3 Trunk => _spine.position;

        /// <summary>One of the places on the body between which current can jump.</summary>
        /// <param name="share">0 to 1, picks which one.</param>
        public Vector3 JointAt(float share) => _joints[Mathf.Min(_joints.Length - 1, (int)(share * _joints.Length))].position;

        /// <summary>Takes a plate away from the body for this tick. Call after <see cref="Tick"/>, which brings it home.</summary>
        /// <param name="facing">Where its outer side looks, in any direction.</param>
        /// <param name="size">1 is as it is on the body. Far from it a plate would look like a splinter.</param>
        /// <param name="share">0 is at home, 1 is there.</param>
        public void Set(int plate, Vector3 place, Vector3 facing, float size, float share) =>
            At(plate).Carry(place, facing, size, share);

        public override void Tick()
        {
            MostAside = 0f;
            Clear(_leftLeg, _rightLeg, _left);
            Clear(_rightLeg, _leftLeg, _right);

            _byTheShoulder[0] = new BodyCapsule(_upperArm.position, _lowerArm.position, UpperArmRadius);
            _byTheShoulder[1] = new BodyCapsule(_lowerArm.position, _hand.position, LowerArmRadius);
            _byTheShoulder[2] = new BodyCapsule(_head.position, _head.TransformPoint(_crown), HeadRadius);
            _byTheShoulder[3] = new BodyCapsule(_spine.position, _neck.position, TrunkRadius);
            Move(_shoulder, _byTheShoulder);
        }

        private void Awake()
        {
            _left = Float(_leftLeg.Plates);
            _right = Float(_rightLeg.Plates);
            _shoulder = new Floating(_shoulderPlate, transform);
            _joints = new[]
            {
                _leftLeg.Foot, _rightLeg.Foot, _leftLeg.Shin, _rightLeg.Shin, _leftLeg.Thigh, _spine, _neck, _head, _lowerArm, _hand,
            };
        }

        private Floating At(int plate) =>
            plate < PerLeg ? _left[plate] : plate < PerLeg * 2 ? _right[plate - PerLeg] : _shoulder;

        private Floating[] Float(Plate[] plates)
        {
            var floating = new Floating[plates.Length];
            for (var i = 0; i < plates.Length; i++) floating[i] = new Floating(plates[i], transform);
            return floating;
        }

        private void Clear(in Leg own, in Leg other, Floating[] plates)
        {
            _byTheLeg[0] = new BodyCapsule(own.Thigh.position, own.Shin.position, OwnThighRadius);
            _byTheLeg[1] = new BodyCapsule(own.Shin.position, own.Foot.position, OwnShinRadius);
            _byTheLeg[2] = new BodyCapsule(own.Foot.position, own.Toes.position, OwnFootRadius);
            _byTheLeg[3] = new BodyCapsule(own.Toes.position, own.Toes.TransformPoint(own.Tip), OwnToesRadius);
            _byTheLeg[4] = new BodyCapsule(other.Thigh.position, other.Shin.position, OtherThighRadius);
            _byTheLeg[5] = new BodyCapsule(other.Shin.position, other.Foot.position, OtherShinRadius);
            _byTheLeg[6] = new BodyCapsule(other.Foot.position, other.Toes.position, OtherFootRadius);
            foreach (var plate in plates) Move(plate, _byTheLeg);
        }

        private void Move(Floating plate, BodyCapsule[] body) =>
            MostAside = Mathf.Max(MostAside, plate.Tick(body, transform.position.y + FloorGap));

        /// <summary>One plate, with how far it is aside. That is kept as its limb sees it, so it turns along with a kick.</summary>
        private sealed class Floating
        {
            private readonly Plate _plate;
            private readonly Transform _limb;
            private readonly Vector3 _home;
            private readonly Vector3[] _points;
            private readonly Quaternion _homeTurn;
            private readonly Vector3 _homeSize;

            /// <summary>How it is turned when its outer side looks forward, as seen by the figure.</summary>
            private readonly Quaternion _facingForward;
            private Vector3 _aside;

            public Floating(in Plate plate, Transform figure)
            {
                _plate = plate;
                _limb = plate.Bone.parent;
                _home = plate.Bone.localPosition;
                _homeTurn = plate.Bone.localRotation;
                _homeSize = plate.Bone.localScale;
                var outward = Quaternion.Inverse(figure.rotation) * (plate.Bone.position - _limb.position);
                outward.y = 0f;
                _facingForward = Quaternion.Inverse(Quaternion.LookRotation(outward)) * Quaternion.Inverse(figure.rotation) *
                    plate.Bone.rotation;
                _points = new Vector3[plate.Points.Length];
            }

            public Vector3 Center => _plate.Bone.position;

            public void Carry(Vector3 place, Vector3 facing, float size, float share)
            {
                var bone = _plate.Bone;
                bone.localScale = _homeSize * Mathf.Lerp(1f, size, share);
                var turn = facing == Vector3.zero ? bone.rotation : Quaternion.LookRotation(facing) * _facingForward;
                bone.SetPositionAndRotation(
                    Vector3.Lerp(bone.position, place, share), Quaternion.Slerp(bone.rotation, turn, share));
            }

            /// <returns>How far it is aside, in meters.</returns>
            public float Tick(BodyCapsule[] body, float floor)
            {
                var bone = _plate.Bone;
                bone.localPosition = _home;
                bone.localRotation = _homeTurn;
                bone.localScale = _homeSize;
                for (var i = 0; i < _points.Length; i++) _points[i] = bone.TransformPoint(_plate.Points[i]);

                var aside = GivingWay.WayOut(_points, _limb.rotation * (_aside * KeptPerTick), body, floor);
                _aside = Quaternion.Inverse(_limb.rotation) * aside;
                bone.position += aside;
                return aside.magnitude;
            }
        }
    }
}
