using System;

namespace Threnos.Combat
{
    /// <summary>
    /// The space a strike covers, in millimeters: from the fighter's center forward to <see cref="Reach"/>, between
    /// two heights. It has no width because fighters always face each other.
    /// </summary>
    public readonly struct HitBox
    {
        public HitBox(int reach, int bottom, int top)
        {
            if (reach < 1) throw new ArgumentOutOfRangeException(nameof(reach), reach, "Must be 1 or more.");
            if (bottom < 0) throw new ArgumentOutOfRangeException(nameof(bottom), bottom, "Must be 0 or more.");
            if (top <= bottom) throw new ArgumentOutOfRangeException(nameof(top), top, "Must be above the bottom.");

            Reach = reach;
            Bottom = bottom;
            Top = top;
        }

        public int Reach { get; }
        public int Bottom { get; }
        public int Top { get; }

        public bool Touches(int distance, int targetRadius, int targetHeight) =>
            distance - targetRadius <= Reach && Bottom < targetHeight;
    }
}
