using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Shows a body between two ticks. On a screen that cannot show 60 pictures a second evenly, some ticks would be seen once and others
    /// twice, and everything that moves would judder. The price is that the body is seen up to one tick later, so it is only for those.
    /// </summary>
    internal sealed class BetweenTicks
    {
        /// <summary>Meters, and degrees. Farther in one tick is no movement but another place, and nobody is ever between the two.</summary>
        private const float FarthestMove = 0.6f;
        private const float WidestTurn = 100f;

        private readonly Transform[] _parts;
        private readonly Vector3[] _placesBefore;
        private readonly Vector3[] _places;
        private readonly Quaternion[] _turnsBefore;
        private readonly Quaternion[] _turns;
        private bool _knowsOne;
        private bool _isBetween;

        public BetweenTicks(Transform body)
        {
            _parts = body.GetComponentsInChildren<Transform>(true);
            _placesBefore = new Vector3[_parts.Length];
            _places = new Vector3[_parts.Length];
            _turnsBefore = new Quaternion[_parts.Length];
            _turns = new Quaternion[_parts.Length];
        }

        /// <summary>Call after each tick, when the body has its pose.</summary>
        public void Take()
        {
            for (var i = 0; i < _parts.Length; i++)
            {
                if (_parts[i] == null) continue;

                _parts[i].GetLocalPositionAndRotation(out var place, out var turn);
                var jumps = !_knowsOne || (place - _places[i]).sqrMagnitude > FarthestMove * FarthestMove ||
                    Quaternion.Angle(turn, _turns[i]) > WidestTurn;
                _placesBefore[i] = jumps ? place : _places[i];
                _turnsBefore[i] = jumps ? turn : _turns[i];
                _places[i] = place;
                _turns[i] = turn;
            }

            _knowsOne = true;
            _isBetween = false;
        }

        /// <param name="share">0 is the tick before the last, 1 the last one.</param>
        public void Show(float share)
        {
            if (!_knowsOne) return;

            for (var i = 0; i < _parts.Length; i++)
            {
                if (_parts[i] == null) continue;

                _parts[i].SetLocalPositionAndRotation(
                    Vector3.Lerp(_placesBefore[i], _places[i], share), Quaternion.Slerp(_turnsBefore[i], _turns[i], share));
            }

            _isBetween = true;
        }

        /// <summary>Call before anything asks where the body is. Every tick goes on from the pose of the last one.</summary>
        public void PutBack()
        {
            if (!_isBetween) return;

            for (var i = 0; i < _parts.Length; i++)
                if (_parts[i] != null) _parts[i].SetLocalPositionAndRotation(_places[i], _turns[i]);
            _isBetween = false;
        }

        /// <summary>The body stands somewhere else now, and did not go there.</summary>
        public void Forget()
        {
            _knowsOne = false;
            _isBetween = false;
        }
    }
}
