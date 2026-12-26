using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Two Stones and Boulder: the rocks before they are thrown, on their way, and what is left of them. Where they are always
    /// follows from the fight, so a reset can leave nothing behind.
    /// </summary>
    internal sealed class RockThrows
    {
        private const int MostHeld = MoveData.MostRocks;
        private const float SmallRadius = 0.175f;
        private const float BigRadius = 0.41f;

        /// <summary>Degrees for each meter of flight.</summary>
        private const float SmallTurn = 95f;
        private const float BigTurn = 70f;
        private const float HeldTurn = 1.1f;

        private const int Life = 95;
        private const int BigLife = 120;
        private const float StampCrack = 1f;
        private const float StoneCrack = 1.15f;
        private const float BoulderCrack = 2.3f;
        private const int CrackLife = 110;

        /// <summary>Puffs of a trail are this many millimeters apart.</summary>
        private const int TrailGap = 300;

        /// <summary>How far the middle of a rock is ahead of the skin when it breaks, in meters: it has gone in a little by then.</summary>
        private const float SmallDepth = 0.045f;
        private const float BigDepth = 0.287f;

        /// <summary>The middle of a rock that breaks on a body is never higher. From close by it comes down on the head.</summary>
        private const float HighestHit = 1.6f;

        /// <summary>For the camera, in meters. A rock over his head needs more room than he does.</summary>
        private const float BoulderHeadroom = 0.75f;

        private readonly Rubble _rubble;
        private readonly FloorCracks _cracks;
        private readonly StoneDust _dust;
        private readonly RockShape[] _small;
        private readonly RockShape _big;
        private readonly Held[] _held = new Held[MostHeld];
        private readonly Flight[] _flights = new Flight[MoveData.MostRocks + 1];
        private int _lastFrame;

        public RockThrows(Rubble rubble, FloorCracks cracks, StoneDust dust)
        {
            _rubble = rubble;
            _cracks = cracks;
            _dust = dust;
            _small = new[]
            {
                RockShape.Carve(311, new Vector3(0.42f, 0.31f, 0.36f), 6, 11, 0.24f),
                RockShape.Carve(677, new Vector3(0.36f, 0.35f, 0.41f), 6, 12, 0.26f),
            };
            _big = RockShape.Carve(1571, new Vector3(0.94f, 0.84f, 0.9f), 10, 20, 0.44f);
        }

        /// <summary>Whether a rock met somebody on this tick.</summary>
        public bool HasHit { get; private set; }

        /// <summary>Where that was.</summary>
        public Vector3 Place { get; private set; }

        /// <summary>Meters above his head that have to be in the picture.</summary>
        public float Headroom { get; private set; }

        /// <summary>How many rocks he holds or lets hang.</summary>
        internal int HeldCount
        {
            get
            {
                var count = 0;
                foreach (var held in _held)
                    if (held.IsShown) count++;
                return count;
            }
        }

        public RockShape Big => _big;

        public void Forget()
        {
            for (var i = 0; i < _held.Length; i++) _held[i] = default;
            for (var i = 0; i < _flights.Length; i++) _flights[i] = default;
            _lastFrame = 0;
            HasHit = false;
            Headroom = 0f;
        }

        /// <param name="frame">The frame to show, which in slow motion can lie between two.</param>
        /// <param name="hands">The middle between both hands, in the world.</param>
        /// <param name="foot">Where he stamps.</param>
        public void Tick(Fight fight, FighterState side, float frame, Vector3 hands, Vector3 foot)
        {
            HasHit = false;
            // First the flying ones: a rock that was just thrown needs the place it was held at.
            for (var i = 0; i < _flights.Length; i++) Fly(fight, side, i);

            var move = side.Action == FighterAction.Attack && side.Move.Effect == MoveEffect.Rocks ? side.Move : null;
            if (move == null || side.Frame < _lastFrame) _lastFrame = 0;
            if (move != null) OpenTheFloor(side, move, foot);

            var isBig = move != null && StonePath.IsBig(move);
            Headroom = isBig && side.Frame < StonePath.ThrowFrame(move, 0) + 6 ? BoulderHeadroom : 0f;
            for (var i = 0; i < _held.Length; i++)
            {
                if (move != null && StonePath.IsHeld(move, i, side.Frame)) Hold(side, move, i, frame, hands);
                else LetGo(move, side.Frame, i);
            }

            if (move != null) _lastFrame = side.Frame;
        }

        private bool Passes(FighterState side, int frame) => _lastFrame < frame && side.Frame >= frame;

        private void OpenTheFloor(FighterState side, MoveData move, Vector3 foot)
        {
            if (StonePath.IsBig(move))
            {
                var hole = Beside(side, new Vector3(0f, 0f, 0.7f));
                if (Passes(side, StonePath.CrackFrame))
                {
                    _cracks.Open(hole, BoulderCrack, CrackLife + 40);
                    _dust.Ring(hole, 5, 0.9f, 0.7f, 36, 0.4f);
                    _rubble.Grit(hole, Vector3.up, 0.6f, 6, 0.06f, 2.4f);
                }

                if (!Passes(side, StonePath.PullFrame + 3)) return;

                // The rock pushes the floor up around it.
                _dust.Ring(hole, 7, 1.7f, 1.1f, 44, 0.5f);
                _rubble.Grit(hole, Vector3.up, 0.9f, 12, 0.11f, 3.4f);
                return;
            }

            if (!Passes(side, StonePath.StampFrame)) return;

            _cracks.Open(foot, StampCrack, CrackLife);
            _dust.Ring(foot, 5, 1.6f, 0.6f, 30, 0.42f);
            for (var i = 0; i < move.Hits; i++)
            {
                var hole = Beside(side, StonePath.Stone(i, StonePath.StampFrame, int.MaxValue));
                _cracks.Open(hole, StoneCrack, CrackLife);
                _dust.Ring(hole, 4, 1f, 0.65f, 36, 0.45f);
                _rubble.Grit(hole, Vector3.up, 0.45f, 8, 0.075f, 3.6f);
            }
        }

        private void Hold(FighterState side, MoveData move, int index, float frame, Vector3 hands)
        {
            ref var held = ref _held[index];
            var isBig = StonePath.IsBig(move);
            var ahead = GroundSpace.ToWorld(side.Aim);
            var path = Beside(
                side, isBig ? StonePath.Boulder(frame) : StonePath.Stone(index, frame, StonePath.ThrowFrame(move, index)));
            var place = isBig ? StonePath.InHands(hands, ahead.normalized, BigRadius, path) : path;
            var turn = Quaternion.LookRotation(ahead, Vector3.up) * (isBig
                ? Quaternion.Euler(-frame * HeldTurn, 24f, 0f)
                : Quaternion.Euler(14f - frame * HeldTurn, index * 40f + frame * HeldTurn, 9f));
            held.IsShown = true;
            held.IsBig = isBig;
            held.Pose = new Pose(place, turn);
            _rubble.Show(ShapeOf(isBig, index), held.Pose, 1f);

            // What still falls off it while it comes up.
            if (side.Frame != _lastFrame && side.Frame % (isBig ? 3 : 5) == index && place.y > 0.3f)
                _rubble.Grit(place + Vector3.down * RadiusOf(isBig), Vector3.down, 0.5f, 1, isBig ? 0.06f : 0.035f, 0.8f);
        }

        /// <summary>A rock that is not held any more was thrown, or falls apart because he was hit.</summary>
        private void LetGo(MoveData move, int frame, int index)
        {
            ref var held = ref _held[index];
            if (!held.IsShown) return;

            var wasThrown = move != null && StonePath.IsBig(move) == held.IsBig && frame >= StonePath.ThrowFrame(move, index);
            held.IsShown = false;
            if (!wasThrown) FallApart(held.Pose, held.IsBig, Vector3.zero);
        }

        private void Fly(Fight fight, FighterState side, int slot)
        {
            var rock = side.Rocks[slot];
            ref var flight = ref _flights[slot];
            // A slot can be used again on the tick on which its last rock ended.
            var isNew = rock.IsFlying && (!flight.IsShown || rock.Index != flight.Index || rock.Flown < flight.Flown);
            if (flight.IsShown && (!rock.IsFlying || isNew))
            {
                End(fight, side, flight);
                flight.IsShown = false;
            }

            if (!rock.IsFlying) return;

            var isBig = StonePath.IsBig(rock.Move);
            var ahead = GroundSpace.ToWorld(rock.Aim).normalized;
            var place = GroundSpace.ToWorld(rock.Place) + Vector3.up * StonePath.FlightHeight(rock.Move);
            if (isNew)
            {
                ref var held = ref _held[rock.Index];
                flight = new Flight { IsShown = true, IsBig = isBig, Index = rock.Index, Ahead = ahead, Speed = rock.Move.FlySpeed };
                var hung = held.IsShown ? held.Pose : new Pose(place, Quaternion.LookRotation(ahead, Vector3.up));
                flight.Beside = hung.position - place;
                flight.Turn = hung.rotation;
                _dust.Cloud(hung.position, ahead * 1.2f, 2, 0.2f, isBig ? 0.9f : 0.5f, 26, 0.3f);
            }

            // In slow motion combat waits on every other tick, and the rock goes on by half a step.
            var half = fight.IsSlow && !fight.HasAdvanced ? rock.Move.FlySpeed / 2f : 0f;
            var flown = rock.Flown + half;
            var turned = flown * GroundSpace.MetersPerUnit * (isBig ? BigTurn : SmallTurn);
            var axis = Vector3.Cross(Vector3.up, ahead) + ahead * (rock.Index == 0 ? 0.35f : -0.45f);
            flight.Pose = new Pose(
                place + ahead * (half * GroundSpace.MetersPerUnit) + flight.Beside * StonePath.Beside(flown),
                Quaternion.AngleAxis(turned, axis) * flight.Turn);
            if (rock.Flown / TrailGap > flight.Flown / TrailGap) Trail(flight);
            flight.Flown = rock.Flown;
            _rubble.Show(ShapeOf(isBig, rock.Index), flight.Pose, 1f);
        }

        private void Trail(in Flight flight)
        {
            var place = flight.Pose.position;
            var floor = new Vector3(place.x, 0.1f, place.z);
            _dust.Blow(place - flight.Ahead * 0.1f, flight.Ahead * 0.7f, flight.IsBig ? 0.85f : 0.42f, 24, 0.26f);
            _dust.Blow(floor, flight.Ahead * 1.3f + Vector3.up * 0.2f, flight.IsBig ? 0.9f : 0.5f, 30, flight.IsBig ? 0.4f : 0.24f);
            if (flight.IsBig) _rubble.Grit(place, flight.Ahead, 0.5f, 1, 0.05f, 2.5f);
        }

        private void End(Fight fight, FighterState side, in Flight flight)
        {
            var pose = flight.Pose;
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var what = fight.Events[i];
                var isRock = what.By == side && what.Move != null && what.Move.Effect == MoveEffect.Rocks &&
                    what.Kind is CombatEventKind.HitLanded or CombatEventKind.HitBlocked or CombatEventKind.HitStored;
                var isCaught = what.Kind == CombatEventKind.HitCaught && what.By == side.Opponent;
                if (!isRock && !isCaught) continue;

                // It met the front of the body somewhere on this tick's way.
                var body = GroundSpace.ToWorld(side.Opponent.Position) + Vector3.up * Mathf.Min(pose.position.y, HighestHit);
                var room = side.Opponent.Data.Movement.HurtRadius * GroundSpace.MetersPerUnit + (flight.IsBig ? BigDepth : SmallDepth);
                pose.position = body - flight.Ahead * room;
                HasHit = true;
                Place = pose.position + flight.Ahead * RadiusOf(flight.IsBig);
                if (what.Kind == CombatEventKind.HitLanded) Burst(pose, flight);
                else Split(pose, flight);
                return;
            }

            FallApart(pose, flight.IsBig, flight.Ahead * (flight.Speed * 0.02f));
        }

        /// <summary>A clean hit: into many pieces, to all sides.</summary>
        private void Burst(in Pose pose, in Flight flight)
        {
            var back = -flight.Ahead + Vector3.up * 1.1f;
            if (flight.IsBig)
            {
                _rubble.Shatter(pose, _big.Size, new Vector3Int(3, 3, 3), back * 1.1f, 4.2f, BigLife, 1f);
                _rubble.Grit(pose.position, back, 1f, 26, 0.08f, 7f);
                _dust.Cloud(pose.position, Vector3.up * 0.4f, 9, 0.85f, 1.7f, 52, 0.55f);
                return;
            }

            _rubble.Shatter(pose, _small[flight.Index].Size, new Vector3Int(2, 2, 2), back * 1f, 3.2f, Life, 1f);
            _rubble.Grit(pose.position, back, 1f, 14, 0.055f, 6f);
            _dust.Cloud(pose.position, Vector3.up * 0.3f, 5, 0.45f, 0.95f, 40, 0.5f);
        }

        /// <summary>On a guard: into two halves, one to each side.</summary>
        private void Split(in Pose pose, in Flight flight)
        {
            var size = ShapeOf(flight.IsBig, flight.Index).Size;
            var aside = Vector3.Cross(Vector3.up, flight.Ahead);
            var facing = Quaternion.LookRotation(flight.Ahead, Vector3.up);
            var half = new Vector3(size.x * 0.48f, size.y, size.z);
            var life = flight.IsBig ? BigLife : Life;
            for (var way = -1; way <= 1; way += 2)
            {
                var push = aside * (way * 2.3f) + Vector3.up * (way > 0 ? 2.4f : 1.5f) - flight.Ahead * 1.1f;
                _rubble.Throw(
                    new Pose(pose.position + aside * (way * size.x / 4f), facing), half, push, flight.IsBig ? 3f : 7f, life, 1f);
            }

            _rubble.Grit(pose.position, -flight.Ahead, 0.8f, flight.IsBig ? 12 : 6, 0.045f, 3.5f);
            _dust.Cloud(pose.position, -flight.Ahead * 0.4f, flight.IsBig ? 5 : 2, 0.4f, flight.IsBig ? 1.2f : 0.6f, 32, 0.4f);
        }

        /// <summary>Nothing holds it any more, or it is at the edge of the arena: it breaks and just drops.</summary>
        private void FallApart(in Pose pose, bool isBig, Vector3 velocity)
        {
            var size = ShapeOf(isBig, 0).Size;
            _rubble.Shatter(
                pose, size, isBig ? new Vector3Int(3, 2, 3) : new Vector3Int(2, 2, 1), velocity, isBig ? 0.9f : 0.7f,
                isBig ? BigLife : Life, 1f);
            _rubble.Grit(pose.position, Vector3.up, 1f, isBig ? 10 : 5, 0.05f, 1.8f);
            _dust.Cloud(pose.position, velocity * 0.3f, isBig ? 6 : 3, isBig ? 0.7f : 0.35f, isBig ? 1.3f : 0.7f, 44, 0.42f);
        }

        private RockShape ShapeOf(bool isBig, int index) => isBig ? _big : _small[index];

        private static float RadiusOf(bool isBig) => isBig ? BigRadius : SmallRadius;

        /// <param name="place">x to his right, y up, z ahead.</param>
        private static Vector3 Beside(FighterState side, Vector3 place)
        {
            var ahead = GroundSpace.ToWorld(side.Aim).normalized;
            return GroundSpace.ToWorld(side.Position) + Vector3.Cross(Vector3.up, ahead) * place.x + Vector3.up * place.y +
                ahead * place.z;
        }

        private struct Held
        {
            public bool IsShown;
            public bool IsBig;
            public Pose Pose;
        }

        private struct Flight
        {
            public bool IsShown;
            public bool IsBig;
            public int Index;
            public int Flown;
            public int Speed;
            public Vector3 Ahead;
            public Vector3 Beside;
            public Quaternion Turn;
            public Pose Pose;
        }
    }
}
