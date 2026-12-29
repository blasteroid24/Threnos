using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// What is left of the old look when another clip starts: how far every bone is from where the new clip has it, and how fast it was
    /// moving. Both fade within some ticks. Without the speed a limb would stop dead on every change and then set off again.
    /// </summary>
    internal sealed class Carryover
    {
        /// <summary>A limb keeps its own speed no longer than this, or it would swing far past the new clip.</summary>
        private const int MomentumTicks = 6;

        /// <summary>In one tick. A strike is faster, and whoever breaks one off must not throw the arm away.</summary>
        private const float MostTurn = 14f * Mathf.Deg2Rad;
        private const float MostWay = 0.05f;

        private readonly Transform _hips;
        private readonly Transform[] _bones;
        private readonly Quaternion[] _turns;
        private readonly Quaternion[] _start;
        private readonly Vector3[] _speeds;
        private Quaternion[] _last;
        private Quaternion[] _before;
        private Vector3 _place;
        private Vector3 _speed;
        private Vector3 _startPlace;
        private Vector3 _lastPlace;
        private Vector3 _placeBefore;
        private int _remembered;

        public Carryover(Transform hips, Transform[] bones)
        {
            _hips = hips;
            _bones = bones;
            _turns = new Quaternion[bones.Length];
            _start = new Quaternion[bones.Length];
            _speeds = new Vector3[bones.Length];
            _last = new Quaternion[bones.Length];
            _before = new Quaternion[bones.Length];
        }

        public void Forget() => _remembered = 0;

        /// <summary>Call on every tick once the clips are shown, before anything that must not count as their movement.</summary>
        /// <param name="shift">What was added to the hips and comes back by itself, in the space of their parent.</param>
        public void Remember(Vector3 shift)
        {
            (_before, _last) = (_last, _before);
            _placeBefore = _lastPlace;
            _lastPlace = _hips.localPosition - shift;
            for (var i = 0; i < _bones.Length; i++) _last[i] = _bones[i].localRotation;
            if (_remembered < 2) _remembered++;
        }

        /// <summary>The look of the last tick is what the new clip takes over.</summary>
        /// <param name="shift">What belongs to it although it was not remembered.</param>
        public void Take(Vector3 shift)
        {
            _place = _lastPlace + shift;
            var moves = _remembered == 2;
            _speed = moves ? _lastPlace - _placeBefore : Vector3.zero;
            for (var i = 0; i < _bones.Length; i++)
            {
                _turns[i] = _last[i];
                _speeds[i] = moves ? Turning.Between(_before[i], _last[i]) : Vector3.zero;
            }
        }

        /// <summary>Call once the new clip shows the moment before its first one.</summary>
        public void Measure()
        {
            _startPlace = _hips.localPosition;
            _place -= _startPlace;
            for (var i = 0; i < _bones.Length; i++)
            {
                _start[i] = _bones[i].localRotation;
                _turns[i] *= Quaternion.Inverse(_start[i]);
            }
        }

        /// <summary>Call once it shows its first moment. The speed it has itself needs no help.</summary>
        public void MeasureSpeed()
        {
            _speed = Vector3.ClampMagnitude(_speed - (_hips.localPosition - _startPlace), MostWay);
            for (var i = 0; i < _bones.Length; i++)
                _speeds[i] = Vector3.ClampMagnitude(
                    _speeds[i] - Turning.Between(_start[i], _bones[i].localRotation), MostTurn);
        }

        /// <param name="amount">1 adds the whole distance, 0 none of it.</param>
        /// <param name="tick">Counts from 1 on the first tick of the new clip.</param>
        /// <param name="ticks">In all, until nothing is left.</param>
        public void Add(float amount, int tick, int ticks)
        {
            var momentum = MomentumAt(tick, Mathf.Min(MomentumTicks, ticks));
            _hips.localPosition += _place * amount + _speed * momentum;
            for (var i = 0; i < _bones.Length; i++)
            {
                var turn = Quaternion.Slerp(Quaternion.identity, _turns[i], amount);
                if (momentum > 0f) turn = Turning.By(_speeds[i] * momentum) * turn;
                _bones[i].localRotation = turn * _bones[i].localRotation;
            }
        }

        /// <summary>Sets off with full speed, and has come back without any when the ticks are over.</summary>
        internal static float MomentumAt(int tick, int ticks)
        {
            var left = 1f - tick / (float)ticks;
            return left <= 0f ? 0f : tick * left * left;
        }
    }
}
