using System;

namespace Threnos.Combat
{
    /// <summary>
    /// A point on the floor in whole millimeters. Whole numbers give the same result on every device, which floats
    /// do not promise.
    /// </summary>
    public readonly struct GroundPosition : IEquatable<GroundPosition>
    {
        public GroundPosition(int x, int z)
        {
            X = x;
            Z = z;
        }

        public int X { get; }
        public int Z { get; }

        public int DistanceTo(GroundPosition other)
        {
            long x = other.X - X;
            long z = other.Z - Z;
            return SquareRoot(x * x + z * z);
        }

        /// <summary>The point on the line from <paramref name="center"/> through here, at an exact distance.</summary>
        public GroundPosition AtDistanceFrom(GroundPosition center, int distance)
        {
            var current = center.DistanceTo(this);
            if (current == 0) throw new InvalidOperationException("Two fighters cannot stand on the same point.");

            return new GroundPosition(
                center.X + RoundedDivide((long)(X - center.X) * distance, current),
                center.Z + RoundedDivide((long)(Z - center.Z) * distance, current));
        }

        public GroundPosition MovedAlong(GroundPosition direction, int step)
        {
            var length = default(GroundPosition).DistanceTo(direction);
            return new GroundPosition(
                X + RoundedDivide((long)direction.X * step, length),
                Z + RoundedDivide((long)direction.Z * step, length));
        }

        /// <summary>The step from here to there, as a direction.</summary>
        public GroundPosition To(GroundPosition other) => new GroundPosition(other.X - X, other.Z - Z);

        /// <summary>Where a target is for someone here who strikes along <paramref name="direction"/>.</summary>
        public (int Ahead, int Aside) Locate(GroundPosition target, GroundPosition direction)
        {
            var length = default(GroundPosition).DistanceTo(direction);
            long x = target.X - X;
            long z = target.Z - Z;
            return (RoundedDivide(x * direction.X + z * direction.Z, length),
                Math.Abs(RoundedDivide(x * direction.Z - z * direction.X, length)));
        }

        /// <summary>The nearest point inside a circle around the middle of the arena.</summary>
        public GroundPosition Within(int radius)
        {
            var middle = default(GroundPosition);
            return middle.DistanceTo(this) > radius ? AtDistanceFrom(middle, radius) : this;
        }

        /// <summary>Circles around <paramref name="center"/> to the fighter's left, keeping the same distance.</summary>
        public GroundPosition CircledAround(GroundPosition center, int step)
        {
            var distance = center.DistanceTo(this);
            if (distance == 0) throw new InvalidOperationException("Two fighters cannot stand on the same point.");

            long forwardX = center.X - X;
            long forwardZ = center.Z - Z;
            var moved = new GroundPosition(
                X - RoundedDivide(forwardZ * step, distance),
                Z + RoundedDivide(forwardX * step, distance));
            return moved.AtDistanceFrom(center, distance);
        }

        public bool Equals(GroundPosition other) => X == other.X && Z == other.Z;
        public override bool Equals(object obj) => obj is GroundPosition other && Equals(other);
        public override int GetHashCode() => (X * 397) ^ Z;
        public override string ToString() => $"({X}, {Z})";

        private static int RoundedDivide(long value, int divisor) =>
            (int)((value >= 0 ? value + divisor / 2 : value - divisor / 2) / divisor);

        internal static int SquareRoot(long value)
        {
            if (value == 0) return 0;

            var guess = value;
            var next = (guess + 1) / 2;
            while (next < guess)
            {
                guess = next;
                next = (guess + value / guess) / 2;
            }

            return (int)guess;
        }
    }
}
