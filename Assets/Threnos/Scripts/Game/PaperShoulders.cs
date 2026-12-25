using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Oriel's stiff paper shoulders. No clip moves them. Each point turns part of the way with its arm, and the folded sleeve
    /// under it goes all the way with the arm. Where they would cut into the head or the hair they slide aside at once, and
    /// come back softly. It reads the shape of the skeleton once, standing with arms out.
    /// </summary>
    internal sealed class PaperShoulders : LooseParts
    {
        /// <summary>How much of the way aside is left after a tick.</summary>
        private const float KeptPerTick = 0.8f;

        /// <summary>The floor never pushes them: a body that lies down may lie on its shoulders.</summary>
        private const float NoFloor = float.NegativeInfinity;

        [Serializable]
        private struct Side
        {
            public Transform UpperArm;
            public Transform LowerArm;
            [Tooltip("On the same parent as the upper arm.")] public Transform Point;
            [Tooltip("Its outline, as seen by its bone.")] public Vector3[] PointOutline;
            [Tooltip("On the upper arm.")] public Transform Sleeve;
            [Tooltip("Its outline, as seen by its bone.")] public Vector3[] SleeveOutline;
        }

        /// <summary>A part of the head, the hair or the neck.</summary>
        [Serializable]
        private struct Block
        {
            public Transform Bone;
            [Tooltip("As seen by the bone.")] public Vector3 From;
            [Tooltip("As seen by the bone.")] public Vector3 To;
            [Tooltip("In meters.")] public float Radius;
        }

        [SerializeField] private Side _left;
        [SerializeField] private Side _right;
        [SerializeField, Tooltip("What the paper may not enter.")] private Block[] _head;
        [SerializeField, Range(0f, 1f), Tooltip("How much of the arm's swing the points follow.")] private float _follow;
        [SerializeField, Tooltip("Meters. Farther than this the paper would leave the shoulder.")] private float _farthest;

        private BodyCapsule[] _inTheWay;
        private Shoulder _leftShoulder;
        private Shoulder _rightShoulder;

        /// <summary>How far a piece is moved aside now, in meters.</summary>
        internal float MostAside { get; private set; }

        public override void Tick()
        {
            for (var i = 0; i < _head.Length; i++)
            {
                var block = _head[i];
                _inTheWay[i] = new BodyCapsule(
                    block.Bone.TransformPoint(block.From), block.Bone.TransformPoint(block.To), block.Radius);
            }

            MostAside = Mathf.Max(
                _leftShoulder.Tick(_inTheWay, _follow, _farthest), _rightShoulder.Tick(_inTheWay, _follow, _farthest));
        }

        private void Awake()
        {
            _inTheWay = new BodyCapsule[_head.Length];
            _leftShoulder = new Shoulder(_left);
            _rightShoulder = new Shoulder(_right);
        }

        private sealed class Shoulder
        {
            private readonly Transform _arm;
            private readonly Quaternion _armRest;
            private readonly Vector3 _armAlong;
            private readonly Piece _point;
            private readonly Piece _sleeve;

            public Shoulder(in Side side)
            {
                if (side.Point.parent != side.UpperArm.parent)
                    throw new InvalidOperationException($"{side.Point.name} must be on the same parent as the arm.");

                _arm = side.UpperArm;
                _armRest = _arm.localRotation;
                _armAlong = side.LowerArm.localPosition.normalized;
                _point = new Piece(side.Point, side.PointOutline);
                _sleeve = new Piece(side.Sleeve, side.SleeveOutline);
            }

            /// <returns>How far a piece is aside, in meters.</returns>
            public float Tick(BodyCapsule[] inTheWay, float follow, float farthest)
            {
                var turn = Quaternion.Inverse(_armRest) * _arm.localRotation;
                // An arm that only rolls about its own length must not turn the shoulder.
                var swing = _armRest * Quaternion.FromToRotation(_armAlong, turn * _armAlong) *
                    Quaternion.Inverse(_armRest);
                var point = _point.Tick(Quaternion.Slerp(Quaternion.identity, swing, follow), inTheWay, farthest);
                return Mathf.Max(point, _sleeve.Tick(Quaternion.identity, inTheWay, farthest));
            }
        }

        /// <summary>One stiff piece, with how far it is aside as its parent sees it.</summary>
        private sealed class Piece
        {
            private readonly Transform _bone;
            private readonly Vector3 _home;
            private readonly Quaternion _homeTurn;
            private readonly Vector3[] _outline;
            private readonly Vector3[] _points;
            private Vector3 _aside;

            public Piece(Transform bone, Vector3[] outline)
            {
                _bone = bone;
                _home = bone.localPosition;
                _homeTurn = bone.localRotation;
                _outline = outline;
                _points = new Vector3[outline.Length];
            }

            public float Tick(Quaternion turn, BodyCapsule[] inTheWay, float farthest)
            {
                _bone.localPosition = _home;
                _bone.localRotation = turn * _homeTurn;
                for (var i = 0; i < _points.Length; i++) _points[i] = _bone.TransformPoint(_outline[i]);

                var parent = _bone.parent.rotation;
                var aside = Vector3.ClampMagnitude(
                    GivingWay.WayOut(_points, parent * (_aside * KeptPerTick), inTheWay, NoFloor), farthest);
                _aside = Quaternion.Inverse(parent) * aside;
                _bone.position += aside;
                return aside.magnitude;
            }
        }
    }
}
