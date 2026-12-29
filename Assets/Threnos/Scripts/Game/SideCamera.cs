using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Watches the fight from the side and keeps both fighters in view.</summary>
    internal sealed class SideCamera : MonoBehaviour
    {
        private const float JoltAside = 0.35f;

        /// <summary>The view closes in with each hit of a combo, and lets go when it is over.</summary>
        private const float PushPerHit = 0.025f;
        private const float MostPush = 0.15f;
        private const float KnockoutPush = 0.12f;
        private const float PushInPerTick = 0.3f;
        private const float PushOutPerTick = 0.05f;
        private const float FinisherDistance = 0.9f;

        /// <summary>Meters more on each side for a finisher that goes around the target. Only a narrow picture has to step back for it.</summary>
        private const float RoomAround = 0.45f;

        /// <summary>For somebody who is thrown over a head: it goes up and back, so they do not leave the picture.</summary>
        private const float ThrowRise = 0.65f;
        private const float ThrowDistance = 0.22f;

        /// <summary>A flight is upright and lasts longer than a throw, so both have to fit from head to boots.</summary>
        private const float FlightDistance = 0.2f;
        private const float RisePerTick = 0.14f;
        private const float SinkPerTick = 0.06f;

        /// <summary>The floor takes as much as the hardest hit gives.</summary>
        private const int LandingForce = 16;

        /// <summary>For somebody who comes down out of the air without being slammed.</summary>
        private const int SoftLandingForce = 7;

        /// <summary>Meters off the floor. From here on the view goes as high as it can.</summary>
        private const float FullRiseHeight = 1.1f;

        /// <summary>Of the rise for a throw. More would push the boots of the other one out of the picture.</summary>
        private const float FlightRise = 0.8f;

        /// <summary>For each meter somebody climbs above a usual flight: how far it goes up with them, and how much farther away.</summary>
        private const float ClimbShare = 0.5f;
        private const float ClimbDistance = 0.32f;

        /// <summary>Up to here, in meters. Higher up only the rise goes on, or the fighters would get small.</summary>
        private const float FullDistanceClimb = 1f;

        /// <summary>Whoever dives from up there is on the floor before the view would be, and that is the moment to see.</summary>
        private const float DivePerTick = 0.35f;

        [SerializeField] private Camera _camera;
        [SerializeField, Tooltip("Meters between the camera and the fight when they stand close.")]
        private float _nearest = 4.6f;
        [SerializeField, Tooltip("Empty space kept on each side of the fighters, in meters.")]
        private float _sideMargin = 1.3f;
        [SerializeField] private float _height = 1.35f;
        [SerializeField, Tooltip("The height it looks at. Higher leaves more floor below the fighters.")]
        private float _lookHeight = 1.12f;
        [SerializeField, Tooltip("Seconds it takes to catch up. The delay is what makes a sidestep visible.")]
        private float _catchUpSeconds = 0.22f;
        [SerializeField, Tooltip("How far from the middle of the arena it can go before it meets a wall. 0 is no limit.")]
        private float _farthestOut;
        [Header("Before the first round, while both walk in")]
        [SerializeField, Tooltip("As far away as the walls of every arena allow.")] private float _wideDistance = 7.5f;
        [SerializeField] private float _wideHeight = 1.7f;
        [SerializeField] private float _wideLookHeight = 1.5f;
        [SerializeField] private float _wideFieldOfView = 40f;
        [SerializeField, Range(0f, 1f), Tooltip("How much hits shake the view. 0 turns it off.")]
        private float _shakeAmount = 1f;

        private readonly CameraJolt _jolt = new CameraJolt();
        private Vector3 _middle;
        private Vector3 _side;
        private float _distance;
        private float _push;
        private float _rise;
        private float _flight;
        private float _climb;
        private bool _needsRoom;
        private float _fieldOfView;

        public Camera Camera => _camera;

        /// <summary>Where a finisher wants the view. Set it on each tick.</summary>
        public FinisherShot Shot { private get; set; }

        /// <summary>1 shows the whole place from far away, 0 is the usual view. <see cref="SnapTo"/> ends it.</summary>
        public float WideShare { private get; set; }

        /// <summary>The player's own choice: 0 is a still camera, 1 is all of it.</summary>
        public float ShakeShare { get; set; } = 1f;

        /// <summary>Whether the fighter looks toward the left of the screen, as after passing the opponent.</summary>
        public bool SeesFighterFacingLeft(Fight fight) =>
            Vector3.Dot(_camera.transform.right, ToOpponent(fight)) < 0f;

        public void SnapTo(Fight fight)
        {
            Shot = default;
            WideShare = 0f;
            _side = Vector3.Cross(Vector3.up, ToOpponent(fight)).normalized;
            _jolt.Stop();
            _push = 0f;
            _rise = 0f;
            _flight = 0f;
            _climb = 0f;
            _needsRoom = false;
            (_middle, _side, _distance) = Wanted(fight);
            Place();
        }

        /// <param name="height">Meters the higher one of the two is off the floor.</param>
        /// <param name="climb">Meters somebody is above a usual flight.</param>
        /// <param name="needsRoom">Whether a finisher goes far to both sides, so the view must not come closer for it.</param>
        public void ShowTick(Fight fight, float height = 0f, float climb = 0f, bool needsRoom = false)
        {
            _needsRoom = needsRoom;
            _jolt.Tick();
            for (var i = 0; i < fight.Events.Count; i++)
            {
                // A guard takes the force out of a hit, so the view stays calm.
                var kind = fight.Events[i].Kind;
                if (kind is CombatEventKind.MoveStarted or CombatEventKind.SpecialRefused or CombatEventKind.HitBlocked or
                    CombatEventKind.HitStored or CombatEventKind.StoredHitLost)
                    continue;

                // The freeze says how hard a hit was, combo and all. Only the finisher's own strikes have none.
                var force = kind == CombatEventKind.FinisherStrike ? fight.Events[i].Move.Hit.HitStop : fight.HitStop;
                _jolt.Hit(force, _shakeAmount * ShakeShare);
            }

            var sinks = climb < _climb ? DivePerTick : SinkPerTick;
            var carries = ThrowArc.Carries(fight.Fighter) || ThrowArc.Carries(fight.Opponent);
            var rise = carries ? 1f : FlightRise * Mathf.Clamp01(height / FullRiseHeight);
            _rise = Mathf.Lerp(_rise, rise, rise > _rise ? RisePerTick : sinks);
            _flight = Mathf.Lerp(_flight, carries ? 0f : rise, rise > _flight ? RisePerTick : sinks);
            _climb = Mathf.Lerp(_climb, climb, climb > _climb ? RisePerTick : DivePerTick);
            if (fight.HasNewFrames)
            {
                var landing = Mathf.Max(LandingOf(fight, fight.Fighter), LandingOf(fight, fight.Opponent));
                if (landing > 0) _jolt.Hit(landing, _shakeAmount * ShakeShare);
            }

            var push = PushFor(fight);
            _push = Mathf.Lerp(_push, push, push > _push ? PushInPerTick : PushOutPerTick);
        }

        private static int LandingOf(Fight fight, FighterState side)
        {
            if (ThrowArc.LandsNow(side) || GrabThrow.LandsNow(fight, side) || FallPath.SlamsNow(side)) return LandingForce;
            if (!FallPath.LandsFromAir(side)) return 0;
            return side.HitBy.Hit.Knockdown > 0 ? LandingForce : SoftLandingForce;
        }

        private static float PushFor(Fight fight)
        {
            if (fight.IsInFinisher) return 0f;
            if (fight.HitStop > 0 && (fight.Fighter.Health == 0 || fight.Opponent.Health == 0)) return KnockoutPush;

            var hits = Mathf.Max(fight.Fighter.ComboHits, fight.Opponent.ComboHits);
            return Mathf.Clamp((hits - 1) * PushPerHit, 0f, MostPush);
        }

        public void Follow(Fight fight, float seconds)
        {
            var (middle, side, distance) = Wanted(fight);
            var amount = 1f - Mathf.Exp(-seconds / _catchUpSeconds);
            _middle = Vector3.Lerp(_middle, middle, amount);
            _side = Vector3.Slerp(_side, side, amount);
            _distance = Mathf.Lerp(_distance, distance, amount);
            Place();
        }

        private static Vector3 ToOpponent(Fight fight) =>
            GroundSpace.ToWorld(fight.Opponent.Position) - GroundSpace.ToWorld(fight.Fighter.Position);

        private (Vector3 Middle, Vector3 Side, float Distance) Wanted(Fight fight)
        {
            var toOpponent = ToOpponent(fight);
            var middle = GroundSpace.ToWorld(fight.Opponent.Position) - toOpponent * 0.5f;

            // Stay on the side it is already on, or the view would spin around when a move passes the opponent.
            var side = Vector3.Cross(Vector3.up, toOpponent).normalized;
            if (Vector3.Dot(side, _side) < 0f) side = -side;

            var halfView = Mathf.Tan(_fieldOfView * 0.5f * Mathf.Deg2Rad) * _camera.aspect;
            var distance = Mathf.Max(_nearest, (toOpponent.magnitude * 0.5f + _sideMargin + (_needsRoom ? RoomAround : 0f)) / halfView);
            if (fight.IsInFinisher && !_needsRoom) distance *= FinisherDistance;
            return (middle, side, distance);
        }

        private void Awake() => _fieldOfView = _camera.fieldOfView;

        private Vector3 WithinWalls(in FinisherShot shot)
        {
            if (shot.IsInSky || _farthestOut <= 0f) return shot.Position;

            var level = Vector3.ClampMagnitude(new Vector3(shot.Position.x, 0f, shot.Position.z), _farthestOut);
            return new Vector3(level.x, shot.Position.y, level.z);
        }

        private void Place()
        {
            var back = 1f + ThrowDistance * _rise + FlightDistance * _flight +
                ClimbDistance * Mathf.Min(1f, _climb / FullDistanceClimb);
            var distance = Mathf.Lerp(_distance * (1f - _push * ShakeShare) * back, _wideDistance, WideShare);
            var position = _middle + _side * distance;
            if (_farthestOut > 0f) position = Vector3.ClampMagnitude(position, _farthestOut);
            var up = ThrowRise * _rise + ClimbShare * _climb;
            position += Vector3.up * (Mathf.Lerp(_height, _wideHeight, WideShare) + up);
            var target = _middle + Vector3.up * (Mathf.Lerp(_lookHeight, _wideLookHeight, WideShare) + up);
            if (Shot.Share > 0f)
            {
                position = Vector3.Lerp(position, WithinWalls(Shot), Shot.Share);
                target = Vector3.Lerp(target, Shot.Target, Shot.Share);
            }

            _camera.fieldOfView = Mathf.Lerp(Mathf.Lerp(_fieldOfView, _wideFieldOfView, WideShare), Shot.FieldOfView, Shot.Share);
            var rotation = Quaternion.LookRotation(target - position, Vector3.up);

            position += rotation * new Vector3(JoltAside * _jolt.Height, _jolt.Height, 0f);
            _camera.transform.SetPositionAndRotation(position, rotation);
        }
    }
}
