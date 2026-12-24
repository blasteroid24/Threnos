using System;

namespace Threnos.Combat
{
    /// <summary>
    /// The space a strike covers, in millimeters: from the fighter's center forward to <see cref="Reach"/>, between
    /// two heights, and <see cref="Width"/> to each side of the line the strike goes along.
    /// </summary>
    public readonly struct HitBox
    {
        public HitBox(int reach, int bottom, int top, int width)
        {
            if (reach < 1) throw new ArgumentOutOfRangeException(nameof(reach), reach, "Must be 1 or more.");
            if (bottom < 0) throw new ArgumentOutOfRangeException(nameof(bottom), bottom, "Must be 0 or more.");
            if (top <= bottom) throw new ArgumentOutOfRangeException(nameof(top), top, "Must be above the bottom.");
            if (width < 0) throw new ArgumentOutOfRangeException(nameof(width), width, "Must be 0 or more.");

            Reach = reach;
            Bottom = bottom;
            Top = top;
            Width = width;
        }

        public int Reach { get; }
        public int Bottom { get; }
        public int Top { get; }
        public int Width { get; }

        /// <param name="ahead">How far along the strike's line the target stands. Below 0 is behind the fighter.</param>
        /// <param name="aside">How far the target stands beside that line.</param>
        /// <param name="targetBottom">How far the target is off the floor. A low strike goes under somebody in the air.</param>
        public bool Touches(int ahead, int aside, int targetRadius, int targetHeight, int targetBottom = 0) =>
            ahead > 0 && ahead - targetRadius <= Reach && aside - targetRadius <= Width &&
            Bottom < targetBottom + targetHeight && Top > targetBottom;
    }
}
