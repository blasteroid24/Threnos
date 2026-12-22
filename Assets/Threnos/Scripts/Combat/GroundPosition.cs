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

        private static int SquareRoot(long value)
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
