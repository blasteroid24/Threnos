using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// What Isolde's magnets do: Recall sends the plates out and back, and <see cref="DeadDropShow"/>, <see cref="RailshotShow"/>
    /// and <see cref="GroundedShow"/> are her specials. It only shows what combat did, on combat ticks.
    /// </summary>
    internal sealed class ElectricSpecials
    {
        /// <summary>Her hands thrust out here, and later haul the plates in. The fists reach the hips when most are home.</summary>
        private const int RecallLeadTicks = 11;
        private const int RecallTurnsAfter = 2;
        private const int RecallWayHomeTicks = 14;

        /// <summary>The plates are there just before they hit.</summary>
        private const int EarlyTicks = 1;
        private const float RecallRadius = 0.42f;
        private const float RecallSpread = 0.16f;
        private const float RecallTurn = 7f;

        private const float GoalHeight = 1.05f;
        private const float CenterPerTick = 0.35f;

        /// <summary>They fly around bodies and not through them.</summary>
        private const float Bulge = 0.4f;

        private const int LeashEvery = 3;
        private const int LeashTicks = 9;
        private const float LeashWidth = 0.03f;
        private const float LeashJag = 0.09f;

        private readonly MagnetPlates _plates;
        private readonly Arcs _arcs;
        private readonly Color _color;
        private readonly PlateFormation _formation;
        private readonly DeadDropShow _deadDrop;
        private readonly RailshotShow _railshot;
        private readonly GroundedShow _grounded;
        private Vector3 _center;
        private bool _hasCenter;
        private float _turned;
        private int _wait;

        public ElectricSpecials(MagnetPlates plates, Arcs arcs, ArcRings rings, FloorCracks cracks, Color color)
        {
            _plates = plates;
            _arcs = arcs;
            _color = color;
            _formation = new PlateFormation(plates);
            var current = new Current(plates, arcs, rings, cracks, color);
            _deadDrop = new DeadDropShow(plates, _formation, current);
            _railshot = new RailshotShow(plates, _formation, current);
            _grounded = new GroundedShow(plates, _formation, current);
        }

        /// <summary>Whether the move strikes where the magnets are, and not with a fist or foot.</summary>
        public bool StrikesFar { get; private set; }

        /// <summary>Where that is.</summary>
        public Vector3 Place { get; private set; }

        /// <summary>Whether the small arcs of the plates have to be quiet now.</summary>
        public bool IsSilent { get; private set; }

        /// <summary>How far the farthest plate is on its way out, 0 to 1.</summary>
        internal float MostOut => _formation.MostOut;

        public void Forget()
        {
            _formation.Forget();
            _hasCenter = false;
            StrikesFar = false;
            IsSilent = false;
        }

        /// <summary>Call once per combat tick, after the plates have their places at home.</summary>
        /// <param name="frame">The frame to show, which in slow motion can lie between two.</param>
        /// <param name="body">The middle of the opponent's body, if it is known.</param>
        public void Tick(Fight fight, FighterState side, float frame, Vector3? body)
        {
            StrikesFar = false;
            IsSilent = false;
            if (side.Action == FighterAction.Finisher)
            {
                var middle = body ?? ChestOf(side.Opponent);
                Place = middle + Vector3.up * GroundedShow.ChestAboveMiddle;
                StrikesFar = true;
                _grounded.Tick(fight, side, frame, middle);
                IsSilent = _grounded.IsSilent;
                return;
            }

            switch (side.Action == FighterAction.Attack ? side.Move.Effect : MoveEffect.None)
            {
                case MoveEffect.Recall:
                    SendOut(side, frame, body);
                    break;
                case MoveEffect.DeadDrop:
                    _deadDrop.Tick(fight, side, frame, body);
                    break;
                case MoveEffect.Railshot:
                    _railshot.Tick(fight, side, frame, body);
                    break;
                default:
                    _hasCenter = false;
                    _formation.Release();
                    break;
            }
        }

        private void SendOut(FighterState side, float frame, Vector3? body)
        {
            var frames = side.Move.Frames;
            var holds = side.HasHitCleanly && side.Opponent.Action == FighterAction.Airborne && body.HasValue;
            Follow(holds ? body.Value : GoalOf(side));
            Steer(
                side, frame, frames.FirstActiveFrame - RecallLeadTicks, frames.FirstActiveFrame - EarlyTicks,
                frames.FirstActiveFrame + RecallTurnsAfter,
                frames.FirstActiveFrame + RecallTurnsAfter + RecallWayHomeTicks, RecallRadius, RecallSpread, RecallTurn);
            StrikesFar = true;
            Place = holds ? body.Value : _center;

            if (!IsDue(LeashEvery) || _formation.MostOut < 0.1f) return;

            // One line for each boot: that is what holds them.
            for (var leg = 0; leg < 2; leg++)
            {
                var plate = leg * _plates.PerLeg + (int)(_arcs.Roll() * _plates.PerLeg);
                _arcs.Reach(
                    _plates.FootOf(leg == 0), _plates.CenterOf(plate), LeashWidth, LeashTicks, _color, LeashJag);
            }
        }

        private void Steer(
            FighterState side, float frame, float leaves, float arrives, float turns, float home, float radius, float spread,
            float turn)
        {
            _turned = Mathf.Repeat(_turned + turn, 360f);
            var owner = GroundSpace.ToWorld(side.Position);
            var toOwner = owner - _center;
            toOwner.y = 0f;
            var across = Vector3.Cross(Vector3.up, toOwner).normalized;
            for (var i = 0; i < _plates.Count; i++)
            {
                var share = PlatePath.ShareAt(frame, i, _plates.Count, leaves, arrives, turns, home);
                var outward = PlatePath.Outward(i, _plates.Count, _turned, toOwner);
                var around = across * ((i & 1) == 0 ? Bulge : -Bulge) * Mathf.Sin(share * Mathf.PI);
                _formation.Send(
                    i, _center + outward * radius + Vector3.up * PlatePath.HeightOf(i, spread) + around, outward, 1f, share);
            }
        }

        private void Follow(Vector3 goal)
        {
            _center = _hasCenter ? Vector3.Lerp(_center, goal, CenterPerTick) : goal;
            _hasCenter = true;
        }

        private bool IsDue(int every)
        {
            _wait = Mathf.Min(_wait, every) - 1;
            if (_wait > 0) return false;

            _wait = every;
            return true;
        }

        /// <summary>As far as the move reaches, or up to whoever stands in its way.</summary>
        private static Vector3 GoalOf(FighterState side)
        {
            var box = side.Move.Hit.Box;
            var radius = side.Opponent.Data.Movement.HurtRadius;
            var (ahead, aside) = side.Position.Locate(side.Opponent.Position, side.Aim);
            var meets = ahead > 0 && ahead - radius < box.Reach && aside <= radius + box.Width;
            var length = (meets ? ahead : box.Reach) * GroundSpace.MetersPerUnit;
            return GroundSpace.ToWorld(side.Position) + GroundSpace.ToWorld(side.Aim).normalized * length +
                Vector3.up * GoalHeight;
        }

        private static Vector3 ChestOf(FighterState side) =>
            GroundSpace.ToWorld(side.Position) + Vector3.up * (GoalHeight + side.Height * GroundSpace.MetersPerUnit);
    }
}
