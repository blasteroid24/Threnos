using UnityEngine;

namespace Threnos.Game
{
    /// <summary>The way a chain takes from its far end back to the hand: straight with a little sag, or first around somebody.</summary>
    internal readonly struct ChainPath
    {
        /// <summary>How close it lies to a body, in meters from the middle.</summary>
        private const float WoundRadius = 0.27f;

        /// <summary>Meters of chain in which it comes from the lantern to the body.</summary>
        private const float ClosesIn = 0.5f;

        /// <summary>One turn lies this much higher than the last.</summary>
        private const float Climb = 0.13f;

        private readonly Vector3 _hand;
        private readonly Vector3 _end;
        private readonly Vector3 _middle;
        private readonly Vector3 _loosens;
        private readonly float _sag;
        private readonly float _floor;
        private readonly float _wound;
        private readonly float _straight;

        /// <param name="sag">Meters that the middle hangs below a straight line. It lies on the floor instead of going under it.</param>
        /// <param name="floor">The lowest a link can be.</param>
        /// <param name="middle">Whom it goes around.</param>
        /// <param name="turns">How often. 0 is not at all.</param>
        public ChainPath(Vector3 hand, Vector3 end, float sag, float floor, Vector3 middle = default, float turns = 0f)
        {
            _hand = hand;
            _end = end;
            _middle = middle;
            _sag = sag;
            _floor = floor;
            _wound = turns * 2f * Mathf.PI * WoundRadius;
            _loosens = end;
            _straight = 0f;
            if (turns > 0f) _loosens = Around(_wound);
            _straight = Vector3.Distance(_loosens, hand);
        }

        public float Length => _wound + _straight;

        /// <param name="from">Meters of chain from the far end.</param>
        public Vector3 At(float from)
        {
            if (from < _wound) return Around(from);

            var along = (from - _wound) / Mathf.Max(_straight, 0.001f);
            var place = Vector3.LerpUnclamped(_loosens, _hand, along);
            place.y = Mathf.Max(_floor, place.y - _sag * 4f * along * (1f - along));
            return place;
        }

        private Vector3 Around(float from)
        {
            var outward = _end - _middle;
            outward.y = 0f;
            var radius = Mathf.Lerp(outward.magnitude, WoundRadius, from / ClosesIn);
            var angle = from / WoundRadius;
            var place = _middle + Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.up) * outward.normalized * radius;
            place.y = Mathf.Max(_floor, _end.y + Climb * angle / (2f * Mathf.PI));
            return place;
        }
    }
}
