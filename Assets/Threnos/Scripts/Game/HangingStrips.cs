using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A row of hanging strips, each of two stiff links. Neighbors keep near each other, like the panels of a
    /// coat. A lantern on a strap is a row of one. It advances one combat tick at a time.</summary>
    internal sealed class HangingStrips
    {
        /// <summary>Where a strip starts, where it bends and where it ends.</summary>
        public const int PointsPerStrip = 3;

        private const float GravityPerTick = 2f * 9.81f / (60f * 60f);
        private const float FastestStep = 0.12f;
        private const float NearestShare = 0.6f;
        private const float FarthestShare = 1.15f;
        private const int Passes = 6;

        /// <summary>A wrapped leg can cross a strip within one tick. This much farther out it still counts as inside.</summary>
        private const float CrossedReach = 1.8f;

        /// <summary>How much a strip slides toward its own side when a leg pushes it.</summary>
        private const float SlideOut = 0.25f;
        private const float SlideBack = 1.2f;

        // Where along each link the strip is checked against the body. The end of the link comes last.
        private static readonly float[] UpperChecks = { 0.3f, 0.6f, 1f };
        private static readonly float[] LowerChecks = { 0.35f, 0.7f, 1f };

        private readonly Tuning _tuning;
        private readonly int _strips;
        private readonly Vector3[] _points;
        private readonly Vector3[] _before;
        private readonly float[] _lengths;
        private readonly float[] _gaps;
        private readonly Vector3[] _outward;
        private readonly bool[] _pushed;
        private readonly float[] _speeds;

        /// <param name="rest">Three points for each strip, as they hang at rest.</param>
        public HangingStrips(Vector3[] rest, Tuning tuning)
        {
            _tuning = tuning;
            _strips = rest.Length / PointsPerStrip;
            _points = (Vector3[])rest.Clone();
            _before = (Vector3[])rest.Clone();
            _lengths = new float[rest.Length];
            _gaps = new float[rest.Length];
            _outward = new Vector3[_strips];
            _pushed = new bool[rest.Length];
            _speeds = new float[rest.Length];
            for (var i = 0; i < rest.Length; i++)
            {
                if (i % PointsPerStrip != 0) _lengths[i] = Vector3.Distance(rest[i], rest[i - 1]);
                if (i >= PointsPerStrip) _gaps[i] = Vector3.Distance(rest[i], rest[i - PointsPerStrip]);
            }
        }

        public Vector3 PointOf(int strip, int point) => _points[strip * PointsPerStrip + point];

        /// <summary>Puts every point somewhere at once, at rest.</summary>
        public void Place(Vector3[] points)
        {
            points.CopyTo(_points, 0);
            points.CopyTo(_before, 0);
        }

        /// <summary>Moves everything along with the body.</summary>
        /// <param name="share">1 carries it fully, less lets it trail behind.</param>
        public void Carry(Vector3 from, Vector3 to, Quaternion turn, float share)
        {
            for (var i = 0; i < _points.Length; i++)
            {
                var moved = (to + turn * (_points[i] - from) - _points[i]) * share;
                _points[i] += moved;
                _before[i] += moved;
            }
        }

        /// <param name="shape">The strips as the body would hold them if they were stiff.</param>
        /// <param name="outward">For each strip, the way out of the body.</param>
        public void Tick(Vector3[] shape, Vector3[] outward, BodyCapsule[] body, float floor)
        {
            outward.CopyTo(_outward, 0);
            for (var strip = 0; strip < _strips; strip++)
            {
                var root = strip * PointsPerStrip;
                _points[root] = shape[root];
                for (var i = root + 1; i < root + PointsPerStrip; i++)
                {
                    var step = Vector3.ClampMagnitude((_points[i] - _before[i]) * _tuning.Drag, FastestStep);
                    _before[i] = _points[i];
                    step += Vector3.down * GravityPerTick;
                    _speeds[i] = step.magnitude;
                    _points[i] += step;
                }

                _points[root + 1] += (shape[root + 1] - _points[root + 1]) * _tuning.HoldShape;
                var straight = (_points[root + 1] - _points[root]).normalized * _lengths[root + 2];
                _points[root + 2] += (_points[root + 1] + straight - _points[root + 2]) * _tuning.StayStraight;
            }

            for (var pass = 0; pass < Passes; pass++)
            {
                KeepNeighborsNear();
                for (var strip = 0; strip < _strips; strip++)
                {
                    KeepLengths(strip);
                    LeaveBody(strip, 1, UpperChecks, body);
                    LeaveBody(strip, 2, LowerChecks, body);
                    for (var i = 1; i < PointsPerStrip; i++) StayAbove(strip * PointsPerStrip + i, floor, _outward[strip]);
                    KeepLengths(strip);
                }
            }

            SlowWhatWasPushed();
        }

        private void KeepLengths(int strip)
        {
            var root = strip * PointsPerStrip;
            for (var i = root + 1; i < root + PointsPerStrip; i++)
                _points[i] = _points[i - 1] + (_points[i] - _points[i - 1]).normalized * _lengths[i];
        }

        private void KeepNeighborsNear()
        {
            for (var i = PointsPerStrip; i < _points.Length; i++)
            {
                if (i % PointsPerStrip == 0) continue;
                var across = _points[i] - _points[i - PointsPerStrip];
                var gap = across.magnitude;
                var wanted = Mathf.Clamp(gap, _gaps[i] * NearestShare, _gaps[i] * FarthestShare);
                if (gap < Mathf.Epsilon) continue;
                var correction = across * ((gap - wanted) / gap / 2f);
                _points[i - PointsPerStrip] += correction;
                _points[i] -= correction;
            }
        }

        private void LeaveBody(int strip, int point, float[] checks, BodyCapsule[] body)
        {
            var end = strip * PointsPerStrip + point;
            var thickness = point == 1 ? _tuning.UpperThickness : _tuning.LowerThickness;
            foreach (var along in checks)
            {
                foreach (var part in body)
                {
                    var checkedPoint = Vector3.Lerp(_points[end - 1], _points[end], along);
                    var push = PushOut(checkedPoint, part, part.Radius + thickness, _outward[strip]);
                    // The first point is sewn on, so near it the end has to move farther.
                    if (point == 1)
                    {
                        Push(end, push / along);
                        continue;
                    }

                    var share = 1f / (along * along + (1f - along) * (1f - along));
                    Push(end, push * (along * share));
                    Push(end - 1, push * ((1f - along) * share));
                }
            }
        }

        private static Vector3 PushOut(Vector3 point, in BodyCapsule part, float radius, Vector3 outward)
        {
            var away = point - part.Nearest(point);
            var side = Vector3.Dot(away, outward);
            var reach = part.IsWrapped && side < 0f ? radius * CrossedReach : radius;
            var distance = away.magnitude;
            if (distance >= reach) return Vector3.zero;

            var way = distance > Mathf.Epsilon ? away / distance : outward;
            if (part.IsWrapped) way = (way + outward * (side < 0f ? SlideBack : SlideOut)).normalized;
            var forward = Vector3.Dot(away, way);
            var toSurface = Mathf.Sqrt(Mathf.Max(0f, forward * forward - distance * distance + radius * radius));
            return way * Mathf.Max(0f, toSurface - forward);
        }

        private void Push(int i, Vector3 push)
        {
            if (push == Vector3.zero) return;
            _points[i] += push;
            _pushed[i] = true;
        }

        /// <summary>The body pushes a strip aside without flinging it: it leaves no faster than it came.</summary>
        private void SlowWhatWasPushed()
        {
            for (var i = 0; i < _points.Length; i++)
            {
                if (_pushed[i]) _before[i] = _points[i] - Vector3.ClampMagnitude(_points[i] - _before[i], _speeds[i]);
                _pushed[i] = false;
            }
        }

        /// <summary>Lifts a point out of the floor. It slides outward too, or a strip that stands straight up could not
        /// fold.</summary>
        private void StayAbove(int i, float floor, Vector3 outward)
        {
            var below = floor + _tuning.LowerThickness - _points[i].y;
            if (below > 0f) Push(i, (Vector3.up + outward * SlideOut) * below);
        }

        /// <summary>How heavy and stiff the strips are.</summary>
        [Serializable]
        public struct Tuning
        {
            [Range(0f, 1f), Tooltip("How much speed is left after a tick.")] public float Drag;
            [Range(0f, 1f), Tooltip("How strongly the upper link returns to its place on the body.")] public float HoldShape;
            [Range(0f, 1f), Tooltip("How strongly the lower link lines up with the upper one.")] public float StayStraight;
            [Tooltip("Meters.")] public float UpperThickness;
            [Tooltip("Meters.")] public float LowerThickness;
        }
    }
}
