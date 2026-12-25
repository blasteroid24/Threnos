using System;

namespace Threnos.Combat
{
    /// <summary>
    /// A jump that is part of a move, in millimeters and frames. Low strikes go under the fighter meanwhile, and whoever hits
    /// them knocks them out of the air.
    /// </summary>
    public readonly struct Leap
    {
        /// <param name="height">How far the feet are off the floor at the top.</param>
        /// <param name="leaves">The last frame on the floor.</param>
        /// <param name="lands">The first frame on the floor again.</param>
        public Leap(int height, int leaves, int lands)
        {
            if (height < 1) throw new ArgumentOutOfRangeException(nameof(height), height, "Must be 1 or more.");
            if (leaves < 0) throw new ArgumentOutOfRangeException(nameof(leaves), leaves, "Must be 0 or more.");
            if (lands < leaves + 2) throw new ArgumentOutOfRangeException(nameof(lands), lands, "Must leave time in the air.");

            Height = height;
            Leaves = leaves;
            Lands = lands;
        }

        public int Height { get; }
        public int Leaves { get; }
        public int Lands { get; }

        /// <summary>Up and down like anything that is thrown. 0 on the floor.</summary>
        public int HeightAt(int frame)
        {
            if (frame <= Leaves || frame >= Lands) return 0;

            var whole = Lands - Leaves;
            return 4 * Height * (frame - Leaves) * (Lands - frame) / (whole * whole);
        }
    }
}
