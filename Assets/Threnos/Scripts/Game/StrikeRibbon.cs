using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A smooth streak through the last places a limb was. Combat gives one place per tick, which is far
    /// apart in a fast strike, so a curve fills in the rest.</summary>
    internal sealed class StrikeRibbon
    {
        private const int Points = 8;
        private const int StepsBetween = 4;
        private const int LostPerTick = 2;

        private readonly LineRenderer _line;
        private readonly Vector3[] _points = new Vector3[Points];
        private readonly Vector3[] _curve = new Vector3[(Points - 1) * StepsBetween + 1];
        private int _count;

        public StrikeRibbon(LineRenderer line)
        {
            _line = line;
        }

        public bool IsEmpty => _count == 0;

        public void Clear()
        {
            _count = 0;
            _line.positionCount = 0;
        }

        public void Add(Vector3 point)
        {
            var kept = Mathf.Min(_count, Points - 1);
            for (var i = kept; i > 0; i--) _points[i] = _points[i - 1];
            _points[0] = point;
            _count = kept + 1;
            Draw();
        }

        /// <summary>Lets go of the oldest places.</summary>
        public void Shorten()
        {
            if (_count == 0) return;
            _count = Mathf.Max(0, _count - LostPerTick);
            Draw();
        }

        private void Draw()
        {
            if (_count < 2)
            {
                _line.positionCount = 0;
                return;
            }

            var length = (_count - 1) * StepsBetween + 1;
            for (var i = 0; i < length; i++)
            {
                var from = Mathf.Min(i / StepsBetween, _count - 2);
                _curve[i] = Between(from, (i - from * StepsBetween) / (float)StepsBetween);
            }

            _line.positionCount = length;
            _line.SetPositions(_curve);
        }

        /// <summary>A Catmull-Rom curve: it goes through every point and bends evenly between them.</summary>
        private Vector3 Between(int index, float t)
        {
            var a = _points[Mathf.Max(index - 1, 0)];
            var b = _points[index];
            var c = _points[index + 1];
            var d = _points[Mathf.Min(index + 2, _count - 1)];
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) +
                (3f * b - a - 3f * c + d) * (t * t * t));
        }
    }
}
