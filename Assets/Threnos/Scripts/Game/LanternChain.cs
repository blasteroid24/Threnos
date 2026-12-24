using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Takes Tamsin's lantern off the hip and flies it on its chain. Combat only says when a move hits and where the
    /// lantern is planted; the way there and back is made up here. It moves on combat ticks.
    /// </summary>
    internal sealed class LanternChain : MonoBehaviour
    {
        /// <summary>A throw leaves the hand this many ticks before it can hit.</summary>
        private const int FlightTicks = 7;
        private const int GatherTicks = 6;
        private const int DropTicks = 8;
        private const int HomeTicks = 14;

        /// <summary>A reeled lantern starts to move this many ticks before it can hit, and passes the target in the middle.</summary>
        private const int ReelLeadTicks = 5;
        private const int ReelTicks = 9;

        /// <summary>How long the chain stays around somebody it pulls.</summary>
        private const int HoldTicks = 14;
        private const float ThrowHeight = 1.15f;
        private const float LashHeight = 0.25f;
        private const float HomeArc = 0.35f;
        private const float SlackInFlight = 0.03f;
        private const float SlackOnTheFloor = 0.22f;
        private const float FloorHeight = 0.02f;
        private const int Points = 14;

        [SerializeField, Tooltip("The bone at the top of the lantern.")] private Transform _lantern;
        [SerializeField, Tooltip("The hand at the end of the chain arm.")] private Transform _hand;
        [SerializeField] private LineRenderer _chain;
        [SerializeField, Tooltip("Meters from its top to its foot.")] private float _height;

        private readonly Vector3[] _points = new Vector3[Points];
        private Vector3 _homePlace;
        private Quaternion _upright;
        private Way _way;

        /// <summary>Where it is now, and where it was when its way last changed.</summary>
        private Vector3 _place;
        private Vector3 _from;
        private int _ticks;
        private Vector3 _targetBefore;

        private enum Way
        {
            AtTheHip,
            Flies,
            Planted,
            Returns,
        }

        /// <summary>Whether the current move strikes with the lantern and not with the body.</summary>
        public bool Strikes { get; private set; }

        /// <summary>The middle of the lantern.</summary>
        public Vector3 Place => _lantern.position + Vector3.down * (_height * 0.5f);

        /// <summary>Puts it back on the hip at once.</summary>
        public void Forget()
        {
            _way = Way.AtTheHip;
            Strikes = false;
            _lantern.localPosition = _homePlace;
            _place = _lantern.position;
            _chain.positionCount = 0;
        }

        /// <summary>Call once per combat tick, when the body has its pose.</summary>
        /// <param name="frame">The frame to show of the side's action.</param>
        public void Tick(Fight fight, FighterState side, float frame)
        {
            _lantern.localPosition = _homePlace;
            var hip = _lantern.position;
            Strikes = side.Action == FighterAction.Attack && UsesLantern(side.Move);
            // A throw puts the target on the other side at once, and the lantern needs to know where they came from.
            if (!Strikes || !side.HasHitCleanly) _targetBefore = GroundSpace.ToWorld(side.Opponent.Position);

            var way = side.LanternIsPlanted ? Way.Planted
                : Flies(side, frame) ? Way.Flies
                : _way == Way.AtTheHip ? Way.AtTheHip : Way.Returns;
            if (way != _way)
            {
                _way = way;
                _from = _place;
                _ticks = 0;
            }
            else if (fight.HasAdvanced)
            {
                _ticks++;
            }

            if (_way == Way.Returns && _ticks >= HomeTicks) _way = Way.AtTheHip;
            _place = _way switch
            {
                Way.Flies => side.HasHit ? OnTarget(side) : Thrown(side, frame),
                Way.Planted => Planted(side, frame, hip),
                Way.Returns => Home(_from, hip, _ticks / (float)HomeTicks),
                _ => hip,
            };
            if (_way == Way.AtTheHip)
            {
                _chain.positionCount = 0;
                return;
            }

            _lantern.SetPositionAndRotation(_place, transform.rotation * _upright);
            DrawChain();
        }

        private void Awake()
        {
            _homePlace = _lantern.localPosition;
            _upright = Quaternion.Inverse(transform.rotation) * _lantern.rotation;
            Forget();
        }

        private static bool UsesLantern(MoveData move) => move.PullTo != 0 ||
            move.Effect is MoveEffect.Cast or MoveEffect.Reel or MoveEffect.Lash or MoveEffect.Flare;

        /// <summary>Whether a move keeps it away from the hip: on its way out, or around somebody it pulls.</summary>
        private bool Flies(FighterState side, float frame)
        {
            if (!Strikes) return false;

            var move = side.Move;
            if (side.HasHit)
                return side.HasHitCleanly && move.PullTo != 0 && side.Opponent.HitBy == move && side.Opponent.Frame <= HoldTicks;

            return move.Effect is not (MoveEffect.Reel or MoveEffect.Flare) &&
                frame <= move.Frames.Startup + move.Frames.Active;
        }

        private Vector3 Thrown(FighterState side, float frame)
        {
            var hand = _hand.position;
            var flown = 1f + (frame - side.Move.Frames.FirstActiveFrame) / FlightTicks;
            return flown <= 0f
                ? Vector3.Lerp(_from, hand, Mathf.SmoothStep(0f, 1f, frame / GatherTicks))
                : Vector3.Lerp(hand, EndOf(side), flown);
        }

        private Vector3 Planted(FighterState side, float frame, Vector3 hip)
        {
            var spot = GroundSpace.ToWorld(side.LanternPlace) + Vector3.up * _height;
            if (side.Action == FighterAction.Attack && side.Move.Effect == MoveEffect.Reel)
            {
                var pulled = (frame - side.Move.Frames.FirstActiveFrame + ReelLeadTicks) / ReelTicks;
                if (pulled > 0f) return Home(spot, hip, pulled);
            }

            // Faster and faster, like anything that drops.
            var fallen = Mathf.Min(1f, _ticks / (float)DropTicks);
            return Vector3.Lerp(_from, spot, fallen * fallen);
        }

        private static Vector3 Home(Vector3 from, Vector3 hip, float share)
        {
            var way = Mathf.SmoothStep(0f, 1f, share);
            return Vector3.Lerp(from, hip, way) + Vector3.up * (HomeArc * Mathf.Sin(way * Mathf.PI));
        }

        /// <summary>How far a throw gets: to the front of the other's body, or as far as it reaches.</summary>
        private static Vector3 EndOf(FighterState side)
        {
            var box = side.Move.Hit.Box;
            var radius = side.Opponent.Data.Movement.HurtRadius;
            var (ahead, aside) = side.Position.Locate(side.Opponent.Position, side.Aim);
            var meets = ahead > 0 && ahead - radius < box.Reach && aside <= radius + box.Width;
            var length = (meets ? ahead - radius : box.Reach) * GroundSpace.MetersPerUnit;
            var height = side.Move.Effect == MoveEffect.Lash ? LashHeight : ThrowHeight;
            return GroundSpace.ToWorld(side.Position) + GroundSpace.ToWorld(side.Aim).normalized * length + Vector3.up * height;
        }

        private Vector3 OnTarget(FighterState side)
        {
            var target = side.Opponent;
            var ground = GroundSpace.ToWorld(target.Position);
            if (side.Move.PullTo < 0) ground = ThrowArc.At(_targetBefore, ground, target.Frame);
            var toFighter = GroundSpace.ToWorld(side.Position) - ground;
            toFighter.y = 0f;
            return ground + toFighter.normalized * (target.Data.Movement.HurtRadius * GroundSpace.MetersPerUnit) +
                Vector3.up * ThrowHeight;
        }

        private void DrawChain()
        {
            var from = _hand.position;
            var slack = _way == Way.Planted ? SlackOnTheFloor : SlackInFlight;
            for (var i = 0; i < Points; i++)
            {
                var along = i / (Points - 1f);
                _points[i] = Vector3.Lerp(from, _place, along);
                _points[i].y = Mathf.Max(FloorHeight, _points[i].y - slack * 4f * along * (1f - along));
            }

            _chain.positionCount = Points;
            _chain.SetPositions(_points);
        }
    }
}
