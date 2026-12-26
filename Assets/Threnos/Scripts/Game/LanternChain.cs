using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Takes Tamsin's lantern off the hip and flies it on its chain. Combat only says when a move hits and where the
    /// lantern is on its way home; the rest of the way is made up here. It moves on combat ticks.
    /// </summary>
    internal sealed class LanternChain : MonoBehaviour
    {
        /// <summary>A throw leaves the hand this many ticks before it can hit.</summary>
        internal const int FlightTicks = 7;
        private const int GatherTicks = 9;
        private const int HomeTicks = 12;

        /// <summary>A swing goes from the side to the front, and on to the other side whether it hits or not.</summary>
        internal const int SwingTicks = 9;
        private const int SwingOnTicks = 11;
        private const float SwingFrom = 125f;
        private const float SwingTo = -95f;
        private const float SwingStart = 0.45f;

        /// <summary>How long the chain stays around somebody it pulls. Whoever is thrown is held until they land.</summary>
        private const int HoldTicks = 14;

        /// <summary>For the turn of the chain around somebody who is thrown.</summary>
        private const int WindTicks = 6;

        /// <summary>From the opening of the finisher into its first swing.</summary>
        private const int GripTicks = 7;

        /// <summary>How long she still holds the lantern up when her breath is out.</summary>
        private const int BreathEndTicks = 6;

        /// <summary>From the hand down to the top of the lantern while she blows through it.</summary>
        private const float HeldBelowHand = 0.05f;
        private const float ThrowHeight = 1.15f;
        private const float LashHeight = 0.25f;
        private const float HomeArc = 0.2f;

        /// <summary>Under this the hand is straight above or below the target, and there is no direction across.</summary>
        private const float LeastAcross = 0.01f;
        private const float TautSag = 0.03f;
        private const float LooseSag = 0.2f;

        /// <summary>Like a disc: it spins around the chain while it flies.</summary>
        private const float SpinPerTick = 31f;
        private const float MostTurnPerTick = 40f;

        /// <summary>Meters. Somebody who steps out of its way changes where it goes, and it must not jump there.</summary>
        private const float MostPerTick = 0.6f;
        private const float FloorHeight = 0.03f;

        /// <summary>Meters from the middle of a body to where the lantern lies on it.</summary>
        private const float BodyDepth = 0.30f;

        /// <summary>From the middle of the body to the hand: under the first the hand says nothing about the front.</summary>
        private const float HandIsNear = 0.35f;
        private const float HandIsClear = 0.6f;

        /// <summary>How much of the lantern is above the belt of somebody who is thrown.</summary>
        private const float BeltShare = 0.35f;

        [SerializeField, Tooltip("The bone at the top of the lantern.")] private Transform _lantern;
        [SerializeField, Tooltip("The hand at the end of the chain arm.")] private Transform _hand;
        [SerializeField] private ChainLinks _chain;
        [SerializeField, Tooltip("Meters from its top to its foot.")] private float _height;

        private Vector3 _homePlace;
        private Quaternion _upright;
        private Way _way;

        /// <summary>Where it is now, and where it was when its way last changed.</summary>
        private Vector3 _place;
        private Vector3 _from;
        private int _ticks;

        /// <summary>Whether it goes back to the hip in the hand that caught it.</summary>
        private bool _isCaught;
        private Quaternion _tilt;
        private float _spin;
        private bool _isAcross;
        private Vector3 _targetBefore;
        private Vector3? _target;

        private enum Way
        {
            AtTheHip,
            Flies,

            /// <summary>The four swings of the finisher, and then it holds the target on its chain.</summary>
            Whirls,

            /// <summary>In the hand, in front of her face.</summary>
            IsHeld,

            /// <summary>Back to the hand, after it met nobody.</summary>
            ComesHome,

            /// <summary>From wherever it is to the hip.</summary>
            Returns,
        }

        /// <summary>Whether the current move strikes with the lantern and not with the body.</summary>
        public bool Strikes { get; private set; }

        /// <summary>Whether it is away from the hip.</summary>
        public bool IsOut => _way != Way.AtTheHip;

        public bool IsVisible { private get; set; } = true;

        /// <summary>The middle of the lantern.</summary>
        public Vector3 Place => _lantern.position + _lantern.rotation * Quaternion.Inverse(_upright) * Vector3.down * (_height * 0.5f);

        internal ChainLinks Chain => _chain;

        /// <summary>Puts it back on the hip at once.</summary>
        public void Forget()
        {
            _way = Way.AtTheHip;
            Strikes = false;
            _lantern.localPosition = _homePlace;
            _place = _lantern.position;
            _tilt = Quaternion.identity;
            _isAcross = false;
            _chain.Clear();
        }

        /// <summary>Call once per combat tick, when the body has its pose.</summary>
        /// <param name="frame">The frame to show of the side's action.</param>
        /// <param name="target">The middle of the opponent's body, if it is known. A body that falls is not where it stood.</param>
        public void Tick(Fight fight, FighterState side, float frame, Vector3? target = null)
        {
            _target = target;
            _lantern.localPosition = _homePlace;
            var hip = _lantern.position;
            var finishes = side.Action == FighterAction.Finisher;
            Strikes = finishes || (side.Action == FighterAction.Attack && UsesLantern(side.Move));
            // A throw puts the target on the other side at once, and the lantern needs to know where they came from.
            if (!Strikes || !side.HasHitCleanly) _targetBefore = GroundSpace.ToWorld(side.Opponent.Position);

            var way = finishes && side.Frame < side.Data.Finisher.BurstFrame ? Way.Whirls
                : !finishes && IsHeldNow(side, frame) ? Way.IsHeld
                : !finishes && Flies(side, frame) ? Way.Flies
                : side.LanternComesHome ? Way.ComesHome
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
            if (_way == Way.ComesHome) _isCaught = true;
            else if (_way != Way.Returns) _isCaught = false;
            _place = _way switch
            {
                Way.Whirls => Whirled(side, frame),
                Way.IsHeld => Vector3.Lerp(_from, Held, Mathf.SmoothStep(0f, 1f, frame / GatherTicks)),
                Way.Flies when IsSwung(side) => Swung(side, frame),
                Way.Flies when side.HasHit && _target.HasValue && side.Move.PullTo < 0 =>
                    Vector3.MoveTowards(_place, OnBody(_target.Value), MostPerTick),
                Way.Flies when side.HasHit => OnTarget(side),
                Way.Flies => Vector3.MoveTowards(_place, Thrown(side, frame), MostPerTick),
                Way.ComesHome => Vector3.Lerp(_hand.position, EndOf(side), HomewardLeft(side, frame)),
                Way.Returns => Home(_isCaught ? _hand.position : _from, hip, _ticks / (float)HomeTicks),
                _ => hip,
            };
            if (_way == Way.AtTheHip)
            {
                _tilt = Quaternion.identity;
                _spin = 0f;
                _chain.Clear();
                return;
            }

            Turn(side, frame, fight.HasAdvanced);
            _chain.Lay(new ChainPath(
                _hand.position, _place, SagOf(side, frame), FloorHeight, MiddleOf(side), TurnsAround(side, frame)));
        }

        private void Awake()
        {
            _homePlace = _lantern.localPosition;
            _upright = Quaternion.Inverse(transform.rotation) * _lantern.rotation;
            Forget();
        }

        private void LateUpdate()
        {
            if (IsVisible) _chain.Draw(gameObject.layer);
        }

        /// <summary>Only asks about the move, so it needs to belong to somebody with a lantern.</summary>
        internal static bool UsesLantern(MoveData move) =>
            move.PullTo != 0 || move.Effect is MoveEffect.Cast or MoveEffect.Lash or MoveEffect.Flare or MoveEffect.Finisher;

        private static bool IsSwung(FighterState side) => side.Move.Effect == MoveEffect.Lash;

        private Vector3 Held => _hand.position + Vector3.down * HeldBelowHand;

        private bool IsHeldNow(FighterState side, float frame) => Strikes && side.Move.Effect == MoveEffect.Flare &&
            frame <= side.Move.Frames.Startup + side.Move.Frames.Active + BreathEndTicks;

        /// <summary>Whether a move keeps it away from the hip: on its way out, or around somebody it pulls.</summary>
        private bool Flies(FighterState side, float frame)
        {
            if (!Strikes || side.Move.Effect == MoveEffect.Flare) return false;

            var move = side.Move;
            if (IsSwung(side)) return frame <= move.Frames.FirstActiveFrame + SwingOnTicks;
            if (side.HasHit)
                return side.HasHitCleanly && move.PullTo != 0 && side.Opponent.HitBy == move &&
                    side.Opponent.Frame <= (move.PullTo < 0 ? ThrowArc.Ticks : HoldTicks);

            return frame <= move.Frames.Startup + move.Frames.Active;
        }

        private Vector3 Thrown(FighterState side, float frame)
        {
            var hand = _hand.position;
            var flown = 1f + (frame - side.Move.Frames.FirstActiveFrame) / FlightTicks;
            return flown <= 0f
                ? Vector3.Lerp(_from, hand, Mathf.SmoothStep(0f, 1f, frame / GatherTicks))
                : Vector3.Lerp(hand, EndOf(side), flown);
        }

        /// <summary>Low and all the way around in front of her. It passes the front on the frame it can hit.</summary>
        private Vector3 Swung(FighterState side, float frame)
        {
            var late = frame - side.Move.Frames.FirstActiveFrame;
            var swung = 1f + late / SwingTicks;
            if (swung <= 0f)
                return Vector3.Lerp(_from, _hand.position, Mathf.SmoothStep(0f, 1f, frame / GatherTicks));

            var stands = GroundSpace.ToWorld(side.Position);
            var ahead = EndOf(side) - stands;
            var angle = late < 0f ? SwingFrom * (1f - swung) : SwingTo * late / SwingOnTicks;
            var length = late < 0f ? Mathf.Lerp(SwingStart, 1f, swung) : 1f;
            var place = stands + Quaternion.AngleAxis(angle, Vector3.up) * new Vector3(ahead.x, 0f, ahead.z) * length;
            place.y = Mathf.Lerp(_hand.position.y, LashHeight, Mathf.Min(1f, 2f * swung));
            return Vector3.Lerp(_hand.position, place, Mathf.Min(1f, 4f * swung));
        }

        /// <summary>How much of its way back it still has to fly.</summary>
        private static float HomewardLeft(FighterState side, float frame)
        {
            var frames = side.Move.Frames;
            return Mathf.Clamp01(1f - (frame - frames.Startup - frames.Active) / side.Move.ReturnTicks);
        }

        private static Vector3 Home(Vector3 from, Vector3 hip, float share)
        {
            var way = Mathf.SmoothStep(0f, 1f, share);
            return Vector3.Lerp(from, hip, way) + Vector3.up * (HomeArc * Mathf.Sin(way * Mathf.PI));
        }

        /// <summary>How far a throw gets: to the front of the other's body, or as far as it reaches.</summary>
        private static Vector3 EndOf(FighterState side)
        {
            var move = side.Move;
            var reach = move.ReturnTicks > 0 ? side.LanternRange : move.Hit.Box.Reach;
            var radius = side.Opponent.Data.Movement.HurtRadius;
            var (ahead, aside) = side.Position.Locate(side.Opponent.Position, side.Aim);
            var meets = !side.LanternComesHome && ahead > 0 && ahead - radius < reach && aside <= radius + move.Hit.Box.Width;
            var length = (meets ? ahead - radius : reach) * GroundSpace.MetersPerUnit;
            var height = IsSwung(side) ? LashHeight : ThrowHeight;
            return GroundSpace.ToWorld(side.Position) + GroundSpace.ToWorld(side.Aim).normalized * length + Vector3.up * height;
        }

        /// <summary>Where the target stands, or flies.</summary>
        private Vector3 GroundOf(FighterState side)
        {
            var target = side.Opponent;
            var ground = GroundSpace.ToWorld(target.Position);
            return side.Move.PullTo < 0 && side.HasHitCleanly ? ThrowArc.At(_targetBefore, ground, target.Frame) : ground;
        }

        private Vector3 MiddleOf(FighterState side) =>
            _way == Way.Flies ? _target ?? GroundOf(side) : GroundSpace.ToWorld(side.Opponent.Position);

        private float TurnsAround(FighterState side, float frame) => _way switch
        {
            Way.Whirls => LanternSwings.TurnsOn(side.Data.Finisher, frame),
            Way.Flies when side.HasHitCleanly && side.Move.PullTo < 0 => Mathf.Clamp01(_ticks / (float)WindTicks),
            _ => 0f,
        };

        private Vector3 Whirled(FighterState side, float frame)
        {
            var target = GroundSpace.ToWorld(side.Opponent.Position);
            var outward = (target - GroundSpace.ToWorld(side.Position)).normalized;
            var place = LanternSwings.At(side.Data.Finisher, frame, target, outward);
            return Vector3.Lerp(_from, place, Mathf.SmoothStep(0f, 1f, frame / GripTicks));
        }

        /// <summary>On the side of the body that the chain pulls at.</summary>
        private Vector3 OnBody(Vector3 middle)
        {
            var toHand = _hand.position - middle;
            // Up close the hand is past their front already, and the way to it leads into them. Then it lies on her side.
            var toFighter = transform.position - middle;
            toFighter.y = 0f;
            var outward = Vector3.Lerp(
                toFighter.normalized, toHand.normalized, Mathf.InverseLerp(HandIsNear, HandIsClear, toHand.magnitude));
            return middle + outward.normalized * BodyDepth + AcrossOf(toHand) * Vector3.up * (_height * BeltShare);
        }

        private Vector3 OnTarget(FighterState side)
        {
            var target = side.Opponent;
            var ground = GroundOf(side);
            var toFighter = GroundSpace.ToWorld(side.Position) - ground;
            toFighter.y = 0f;
            return ground + toFighter.normalized * (target.Data.Movement.HurtRadius * GroundSpace.MetersPerUnit) +
                Vector3.up * (ThrowHeight + _height * 0.5f);
        }

        /// <summary>Whether it lies against somebody it pulls or throws.</summary>
        private bool IsOnTarget(FighterState side) => _way == Way.Flies && side.HasHitCleanly && side.Move.PullTo != 0;

        /// <summary>Flat against the body. If it went on pointing away from the hand, all of it would be inside them.</summary>
        private static Quaternion AcrossOf(Vector3 toHand)
        {
            var up = Vector3.ProjectOnPlane(Vector3.up, toHand.normalized);
            return up.sqrMagnitude < LeastAcross ? Quaternion.identity : Quaternion.FromToRotation(Vector3.up, up);
        }

        /// <summary>The chain pulls at its top, so out there the top points back at the hand. At the hip it hangs.</summary>
        private void Turn(FighterState side, float frame, bool advances)
        {
            var toHand = _hand.position - _place;
            var isOut = _way != Way.Returns && toHand.sqrMagnitude > 0.05f;
            if (IsOnTarget(side))
            {
                // The blow itself throws it over, so that is done on the tick of the hit.
                var across = AcrossOf(toHand);
                if (!_isAcross) _tilt = across;
                else if (advances) _tilt = Quaternion.RotateTowards(_tilt, across, MostTurnPerTick);
                _spin = 0f;
                _isAcross = true;
            }
            else if (advances)
            {
                _isAcross = false;
                var wanted = isOut ? Quaternion.FromToRotation(Vector3.up, toHand) : Quaternion.identity;
                _tilt = Quaternion.RotateTowards(_tilt, wanted, MostTurnPerTick);
                var isSwung = _way == Way.Whirls && frame <= side.Data.Finisher.LastStrike;
                if (isSwung || (isOut && _way != Way.IsHeld && !side.HasHit)) _spin += SpinPerTick;
                else _spin = Mathf.MoveTowardsAngle(_spin, 0f, SpinPerTick);
            }

            _lantern.SetPositionAndRotation(
                _place, _tilt * Quaternion.AngleAxis(_spin, Vector3.up) * transform.rotation * _upright);
        }

        private float SagOf(FighterState side, float frame) => _way switch
        {
            Way.ComesHome => Mathf.Lerp(TautSag, LooseSag, 1f - HomewardLeft(side, frame)),
            Way.Returns => LooseSag * (1f - _ticks / (float)HomeTicks),
            _ => TautSag,
        };
    }
}
