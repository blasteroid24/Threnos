using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A hanging chain of points that trails behind the head. It advances one combat tick at a time.</summary>
    internal sealed class BraidSwing
    {
        // Heavier than real hair, so walking lifts it a little and it comes to rest quickly.
        private const float GravityPerTick = 2f * 9.81f / (60f * 60f);
        private const float Drag = 0.92f;
        private const float BackDepth = 0.13f;
        private const float FastestStep = 0.12f;
        private const float JumpDistance = 0.5f;
        private const float CarriedShare = 0.65f;
        private const int Passes = 4;

        private readonly Vector3[] _points;
        private readonly Vector3[] _before;
        private readonly float[] _lengths;
        private bool _started;

        public BraidSwing(float[] lengths)
        {
            _lengths = lengths;
            _points = new Vector3[lengths.Length + 1];
            _before = new Vector3[lengths.Length + 1];
        }

        public Vector3 DirectionOf(int link) => (_points[link + 1] - _points[link]).normalized;

        /// <param name="root">Where the braid leaves the head.</param>
        /// <param name="neck">A point inside the body, in front of the braid.</param>
        /// <param name="back">Straight out of the back. The braid stays on this side, so a spin carries it along.</param>
        public void Tick(Vector3 root, Vector3 neck, Vector3 back)
        {
            if (!_started) HangFrom(root);
            var jump = root - _points[0];
            var partly = new Vector3(jump.x * CarriedShare, jump.y, jump.z * CarriedShare);
            Carry(jump.sqrMagnitude > JumpDistance * JumpDistance ? jump : partly);

            _points[0] = root;
            for (var i = 1; i < _points.Length; i++)
            {
                var step = Vector3.ClampMagnitude((_points[i] - _before[i]) * Drag, FastestStep);
                _before[i] = _points[i];
                _points[i] += step + Vector3.down * GravityPerTick;
            }

            for (var pass = 0; pass < Passes; pass++)
            {
                for (var i = 1; i < _points.Length; i++)
                {
                    StayBehind(i, neck, back);
                    var link = _points[i] - _points[i - 1];
                    _points[i] = _points[i - 1] + link.normalized * _lengths[i - 1];
                }
            }
        }

        private void HangFrom(Vector3 root)
        {
            _started = true;
            _points[0] = root;
            for (var i = 1; i < _points.Length; i++) _points[i] = _points[i - 1] + Vector3.down * _lengths[i - 1];
            _points.CopyTo(_before, 0);
        }

        /// <summary>Moves the braid along with the head: partly in normal play, so quick steps do not lift it flat,
        /// and fully when the fighter is placed somewhere else at once. Up and down it always follows fully,
        /// or the bounce of the stance would shake it.</summary>
        private void Carry(Vector3 jump)
        {
            for (var i = 0; i < _points.Length; i++)
            {
                _points[i] += jump;
                _before[i] += jump;
            }
        }

        private void StayBehind(int i, Vector3 neck, Vector3 back)
        {
            var depth = Vector3.Dot(_points[i] - neck, back);
            if (depth >= BackDepth) return;

            // The last position moves too, so the body pushes the braid aside without flinging it.
            var push = back * (BackDepth - depth);
            _points[i] += push;
            _before[i] += push;
        }
    }
}
