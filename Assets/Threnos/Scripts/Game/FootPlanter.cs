using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Keeps standing feet where they are on the floor while clips change and combat moves the body. A foot that has to go
    /// somewhere else is lifted there, one after the other, so nothing slides. It only says how far each foot is from where
    /// the clip has it. Counts in ticks.
    /// </summary>
    internal sealed class FootPlanter
    {
        public const int StepTicks = 9;

        /// <summary>The second foot leaves when the first is this far on its way.</summary>
        private const int NextFootAfter = 6;

        /// <summary>The same for somebody who is driven back and must not fall.</summary>
        private const int CatchTicks = 7;
        private const int NextCatchAfter = 4;

        /// <summary>A foot in the air loses its distance to the clip in this time.</summary>
        private const int LooseTicks = 6;

        /// <summary>In meters and degrees. Nobody sees less, and a step for it would look nervous.</summary>
        private const float LeastDistance = 0.03f;
        private const float LeastTurn = 9f;

        /// <summary>The same while a blow drives the body along: whoever reels has no time to stand neatly.</summary>
        private const float LeastCatch = 0.09f;
        private const float LeastCatchTurn = 25f;

        /// <summary>A leg does not stretch farther than this behind the body. Its foot leaves although the other one is still up, and the
        /// body is thrown back in a short hop.</summary>
        private const float FarthestBehind = 0.19f;

        /// <summary>Meters in one tick. A foot of the clip that is faster is still on its way, however low it is.</summary>
        private const float StandingSpeed = 0.02f;

        /// <summary>Meters, for a long step. A short one stays lower.</summary>
        private const float MostLift = 0.055f;
        private const float LeastLift = 0.012f;
        private const float LiftShare = 0.22f;

        /// <summary>When it is lifted to catch a blow, nobody knows yet how far the step will go.</summary>
        private const float CatchLift = 0.065f;

        private enum Phase
        {
            Planted,
            Loose,
            Stepping,
        }

        /// <summary>The ball of a foot in the world, and which way the toes point.</summary>
        public readonly struct Stand
        {
            public Stand(Vector3 ball, float turn, bool isDown)
            {
                Ball = ball;
                Turn = turn;
                IsDown = isDown;
            }

            public Vector3 Ball { get; }
            public float Turn { get; }
            public bool IsDown { get; }
        }

        /// <summary>What to add to a foot of the clip.</summary>
        public struct Change
        {
            public Vector3 Way;

            /// <summary>Clockwise around the ball, seen from above.</summary>
            public float Turn;
        }

        private struct Foot
        {
            public Phase Phase;
            /// <summary>Where it stands, or where it left from.</summary>
            public Vector3 Place;
            public float Heading;
            public Change Now;

            /// <summary>In the world, on the last tick.</summary>
            public Vector3 Shown;
            public Vector3 Clip;
            public Vector3 Speed;

            /// <summary>The speed it left with.</summary>
            public Vector3 Swing;
            public float Lift;
            public int Ticks;

            /// <summary>How long its step takes.</summary>
            public int StepTicks;
        }

        private readonly Foot[] _feet = new Foot[2];
        private bool _isOn;

        /// <summary>Whether the feet were planted on the last tick.</summary>
        public bool IsOn => _isOn;

        /// <param name="foot">0 is the left one.</param>
        public Change Of(int foot) => _feet[foot].Now;

        public void Forget() => _isOn = false;

        /// <summary>Takes over the feet where another clip left them.</summary>
        /// <param name="clipLeft">Where the clip that starts now has the left foot.</param>
        public void Take(in Stand left, in Stand right, in Stand clipLeft, in Stand clipRight)
        {
            Take(ref _feet[0], left, clipLeft, _isOn);
            Take(ref _feet[1], right, clipRight, _isOn);
            _isOn = true;
        }

        /// <param name="left">Where the clip has the left foot now.</param>
        /// <param name="carried">How far the clip was carried along since the last tick by something it does not know
        /// about. A foot that stands in the clip then stands, although its place in the world goes on.</param>
        public void Tick(FootRule rule, in Stand left, in Stand right, Vector3 carried = default)
        {
            if (!_isOn)
            {
                Take(left, right, left, right);
            }

            if (rule == FootRule.Stands) StepIfNeeded(left, right);
            else if (rule == FootRule.Catches) CatchIfNeeded(left, right);
            Move(ref _feet[0], left, carried);
            Move(ref _feet[1], right, carried);
        }

        private static void Take(ref Foot foot, in Stand shown, in Stand clip, bool wasOn)
        {
            // A foot that already stands is known better than it can be read off the body.
            if (foot.Phase == Phase.Planted && shown.IsDown && foot.Ticks < 0 &&
                Flat(foot.Place - shown.Ball).sqrMagnitude < LeastDistance * LeastDistance) return;

            var speed = wasOn && foot.Phase != Phase.Planted ? Flat(foot.Speed) : Vector3.zero;
            foot = default;
            foot.Place = shown.Ball;
            foot.Shown = shown.Ball;
            foot.Clip = clip.Ball;
            foot.Heading = shown.Turn;
            if (shown.IsDown)
            {
                foot.Phase = Phase.Planted;
                foot.Ticks = -1;
                return;
            }

            foot.Phase = clip.IsDown ? Phase.Stepping : Phase.Loose;
            foot.StepTicks = StepTicks;
            foot.Swing = speed;
            foot.Lift = LiftFor(shown.Ball - clip.Ball);
        }

        /// <summary>One foot at a time, and first the one that is farther off.</summary>
        private void StepIfNeeded(in Stand left, in Stand right)
        {
            var leftIsOff = IsOff(_feet[0], left, LeastDistance, LeastTurn);
            var rightIsOff = IsOff(_feet[1], right, LeastDistance, LeastTurn);
            if (leftIsOff && rightIsOff)
            {
                var leftFirst = Flat(_feet[0].Place - left.Ball).sqrMagnitude >= Flat(_feet[1].Place - right.Ball).sqrMagnitude;
                leftIsOff = leftFirst;
                rightIsOff = !leftFirst;
            }

            if (leftIsOff && MayFollow(_feet[1], NextFootAfter)) Lift(ref _feet[0], StepTicks, LiftFor(_feet[0].Place - left.Ball));
            else if (rightIsOff && MayFollow(_feet[0], NextFootAfter)) Lift(ref _feet[1], StepTicks, LiftFor(_feet[1].Place - right.Ball));
        }

        /// <summary>The foot on the side the body is driven to goes first and catches it. The other one is dragged after.</summary>
        private void CatchIfNeeded(in Stand left, in Stand right)
        {
            var leftIsOff = IsOff(_feet[0], left, LeastCatch, LeastCatchTurn);
            var rightIsOff = IsOff(_feet[1], right, LeastCatch, LeastCatchTurn);
            if (leftIsOff && rightIsOff)
            {
                var way = Flat(left.Ball - _feet[0].Place + right.Ball - _feet[1].Place);
                leftIsOff = Vector3.Dot(left.Ball - right.Ball, way) >= 0f;
                rightIsOff = !leftIsOff;
            }

            if (leftIsOff && (MayFollow(_feet[1], NextCatchAfter) || IsOff(_feet[0], left, FarthestBehind, 180f)))
                Lift(ref _feet[0], CatchTicks, CatchLift);
            else if (rightIsOff && (MayFollow(_feet[0], NextCatchAfter) || IsOff(_feet[1], right, FarthestBehind, 180f)))
                Lift(ref _feet[1], CatchTicks, CatchLift);
        }

        private static bool IsOff(in Foot foot, in Stand clip, float distance, float turn) =>
            foot.Phase == Phase.Planted &&
            (Flat(foot.Place - clip.Ball).sqrMagnitude > distance * distance ||
                Mathf.Abs(Mathf.DeltaAngle(clip.Turn, foot.Heading)) > turn);

        private static bool MayFollow(in Foot other, int ticks) => other.Phase == Phase.Planted || other.Ticks >= ticks;

        private static void Lift(ref Foot foot, int ticks, float height)
        {
            foot.Phase = Phase.Stepping;
            foot.StepTicks = ticks;
            foot.Ticks = 0;
            foot.Swing = Vector3.zero;
            foot.Lift = height;
        }

        private static float LiftFor(Vector3 way) => Mathf.Min(MostLift, LeastLift + LiftShare * Flat(way).magnitude);

        private static void Move(ref Foot foot, in Stand clip, Vector3 carried)
        {
            var clipStands = clip.IsDown &&
                Flat(clip.Ball - foot.Clip - carried).sqrMagnitude < StandingSpeed * StandingSpeed;
            foot.Clip = clip.Ball;
            Move(ref foot, clip, clipStands);
            var shown = clip.Ball + foot.Now.Way;
            foot.Speed = shown - foot.Shown;
            foot.Shown = shown;
        }

        private static void Move(ref Foot foot, in Stand clip, bool clipStands)
        {
            switch (foot.Phase)
            {
                case Phase.Planted when clip.IsDown:
                    foot.Now.Way = Flat(foot.Place - clip.Ball);
                    foot.Now.Turn = Mathf.DeltaAngle(clip.Turn, foot.Heading);
                    return;
                case Phase.Planted:
                    // The clip lifts it. What is left of the distance goes while nobody can see it slide.
                    foot.Phase = Phase.Loose;
                    foot.Ticks = 0;
                    foot.Swing = Vector3.zero;
                    foot.Place.y = clip.Ball.y;
                    break;
            }

            if (foot.Phase == Phase.Stepping && !clip.IsDown)
            {
                // The clip takes it along before its own step is over.
                foot.Phase = Phase.Loose;
                foot.Ticks = 0;
                foot.Place = foot.Shown;
                foot.Heading = clip.Turn + foot.Now.Turn;
                foot.Swing = Flat(foot.Speed);
            }

            if (foot.Phase == Phase.Loose && clipStands)
            {
                // It came down on the last tick, so it stays where it came down.
                Plant(ref foot, clip, Flat(foot.Shown - clip.Ball));
                return;
            }

            foot.Ticks++;
            var all = foot.Phase == Phase.Stepping ? foot.StepTicks : LooseTicks;
            var passed = Mathf.Min(1f, foot.Ticks / (float)all);
            var left = 1f - Mathf.SmoothStep(0f, 1f, passed);
            // It leaves its own place in the world with its own speed, and arrives with the speed of the clip.
            foot.Now.Way = (foot.Place - clip.Ball) * left + foot.Swing * (all * passed * (1f - passed) * (1f - passed));
            foot.Now.Turn = Mathf.DeltaAngle(clip.Turn, foot.Heading) * left;
            if (foot.Phase == Phase.Stepping) foot.Now.Way.y += foot.Lift * Mathf.Sin(passed * Mathf.PI);

            if (foot.Phase == Phase.Stepping && passed >= 1f) Plant(ref foot, clip, Flat(foot.Now.Way));
        }

        private static void Plant(ref Foot foot, in Stand clip, Vector3 way)
        {
            foot.Phase = Phase.Planted;
            foot.Ticks = -1;
            foot.Now.Way = way;
            foot.Place = clip.Ball + way;
            foot.Heading = clip.Turn + foot.Now.Turn;
        }

        private static Vector3 Flat(Vector3 way) => new Vector3(way.x, 0f, way.z);
    }
}
