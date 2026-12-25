using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Three sharp sheets that a gust carries out of her hands, one after the other. Each is at the end of its way on the tick
    /// on which combat lets it cut.</summary>
    internal sealed class PaperBlades
    {
        private const int FlightTicks = 6;
        private const int GlideTicks = 9;
        private const float Size = 0.5f;
        private const float Beyond = 0.55f;
        private const float SpinPerTick = 41f;
        private const float TickOut = 3f;
        private const int GustScraps = 4;
        private const int CutScraps = 7;

        /// <summary>How high each one flies, and how far to the side it swings on its way, in meters.</summary>
        private static readonly Vector2[] Lines = { new Vector2(1.32f, 0.16f), new Vector2(1.05f, -0.2f), new Vector2(1.2f, 0.1f) };

        private readonly PaperSheets _sheets;
        private readonly bool[] _isSpent = new bool[Lines.Length];
        private MoveData _move;
        private int _thrown;

        public PaperBlades(PaperSheets sheets) => _sheets = sheets;

        /// <summary>Whether one of them met somebody on this tick.</summary>
        public bool HasHit { get; private set; }

        public Vector3 Place { get; private set; }

        public void Forget()
        {
            _move = null;
            HasHit = false;
        }

        /// <param name="hands">Between both hands, in the world.</param>
        public void Tick(Fight fight, FighterState side, float frame, Vector3 hands)
        {
            HasHit = false;
            if (side.Action != FighterAction.Attack || side.Move.Effect != MoveEffect.Blades)
            {
                _move = null;
                return;
            }

            if (_move == null || side.Frame == 1)
            {
                for (var i = 0; i < _isSpent.Length; i++) _isSpent[i] = false;
                _thrown = 0;
            }

            _move = side.Move;
            var ahead = GroundSpace.ToWorld(side.Aim).normalized;
            var from = GroundSpace.ToWorld(side.Position);
            var reach = _move.Hit.Box.Reach * GroundSpace.MetersPerUnit;
            var surface = (side.Position.DistanceTo(side.Opponent.Position) - side.Opponent.Data.Movement.HurtRadius) *
                GroundSpace.MetersPerUnit;
            for (var i = 0; i < Lines.Length; i++)
            {
                var since = frame - CutFrame(_move, i);
                if (since < -FlightTicks || since > GlideTicks || _isSpent[i]) continue;

                if (_thrown <= i)
                {
                    _thrown = i + 1;
                    _sheets.Scatter(hands, ahead, 0.35f, GustScraps, 0.09f, 5.5f, 34);
                }

                var pose = PoseAt(since, Lines[i], hands, from, ahead, reach);
                _sheets.Show(_sheets.Blade, pose, Size * Mathf.Clamp01((GlideTicks - since) / TickOut));
            }

            for (var i = 0; i < fight.Events.Count; i++)
            {
                var hit = fight.Events[i];
                if (hit.By != side || hit.IsByDecoy || hit.Move != _move ||
                    hit.Kind is not (CombatEventKind.HitLanded or CombatEventKind.HitBlocked)) continue;

                var blade = BladeAt(_move, side.Frame);
                _isSpent[blade] = true;
                HasHit = true;
                Place = from + ahead * Mathf.Max(0.2f, surface) + Vector3.up * Lines[blade].x;
                _sheets.Scatter(Place, -ahead + Vector3.up * 0.7f, 0.8f, CutScraps, 0.13f, 3.4f);
            }
        }

        /// <summary>The frame on which one of them can cut first.</summary>
        internal static int CutFrame(MoveData move, int blade) => move.Frames.FirstActiveFrame + blade * move.HitGap;

        internal static int BladeAt(MoveData move, int frame) => Mathf.Clamp(
            (frame - move.Frames.FirstActiveFrame) / move.HitGap, 0, Lines.Length - 1);

        /// <param name="since">Ticks since it can cut, below 0 before.</param>
        private static Pose PoseAt(float since, Vector2 line, Vector3 hands, Vector3 from, Vector3 ahead, float reach)
        {
            var right = Vector3.Cross(Vector3.up, ahead);
            var end = from + ahead * reach + Vector3.up * line.x;
            Vector3 place;
            if (since <= 0f)
            {
                var share = 1f + since / FlightTicks;
                place = Vector3.Lerp(hands, end, share) + right * (line.y * Mathf.Sin(share * Mathf.PI));
            }
            else
            {
                // Nobody was there: it sails on and loses the wind.
                var share = 1f - Mathf.Pow(1f - since / GlideTicks, 2f);
                place = end + ahead * (Beyond * share) + Vector3.down * (0.18f * share * share);
            }

            return new Pose(place, Quaternion.LookRotation(ahead) * Quaternion.Euler(4f, 0f, since * SpinPerTick));
        }
    }
}
