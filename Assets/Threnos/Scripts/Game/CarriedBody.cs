using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The way of somebody who is thrown by the hands of another. It hangs on the one who throws, so the grip holds, and it ends
    /// where combat has the target, which at the edge of the arena is nearer than the clip thinks.
    /// </summary>
    internal sealed class CarriedBody
    {
        /// <summary>The hands meet a target who stands a little off. They pull them in during the freeze of the grip.</summary>
        private const float PullInTicks = 8f;

        private static readonly Quaternion FaceToFace = Quaternion.AngleAxis(180f, Vector3.up);

        private CapturedGrab _grab;
        private Vector3 _from;
        private Quaternion _fromFacing;
        private Vector3 _hands;
        private Quaternion _handsFacing;
        private float _shownTicks;

        /// <summary>Whether somebody is carried, or lies where they were put.</summary>
        public bool IsOn => _grab != null;

        /// <summary>True on the first shown tick only.</summary>
        public bool Starts { get; private set; }

        public AnimationClip Clip => _grab.Target;

        /// <param name="place">Where the body was shown until now.</param>
        /// <param name="facing">How it was turned.</param>
        public void Start(CapturedGrab grab, Vector3 place, Quaternion facing)
        {
            _grab = grab;
            _from = place;
            _fromFacing = facing;
            _shownTicks = 0f;
        }

        public void Stop() => _grab = null;

        /// <summary>Call on every tick while the throw goes on. Afterwards the way goes on from the last place.</summary>
        /// <param name="facing">The way the thrower looked before the throw.</param>
        public void Follow(Vector3 thrower, Quaternion facing)
        {
            _hands = thrower;
            _handsFacing = facing;
        }

        /// <summary>One shown tick, also in a freeze.</summary>
        public void Tick(float pace)
        {
            Starts = _shownTicks == 0f;
            _shownTicks += pace;
        }

        /// <summary>The moment of <see cref="Clip"/>.</summary>
        public float Seconds(float ticks) => GrabThrow.TargetSeconds(ticks, _grab.LandTime);

        /// <param name="ticks">Since the grip. In slow motion it can lie between two.</param>
        /// <param name="place">Where combat has the target.</param>
        public Vector3 At(float ticks, Vector3 place, out Quaternion facing)
        {
            var way = _hands + _handsFacing * _grab.WayAt(Seconds(ticks));
            var missing = place - _hands - _handsFacing * _grab.End;
            way += missing * Mathf.SmoothStep(0f, 1f, ticks / GrabThrow.LandTick);

            var pulledIn = Mathf.SmoothStep(0f, 1f, _shownTicks / PullInTicks);
            facing = Quaternion.Slerp(_fromFacing, _handsFacing * FaceToFace, pulledIn);
            return Vector3.Lerp(_from, way, pulledIn);
        }
    }
}
