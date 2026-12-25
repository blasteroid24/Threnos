using System;

namespace Threnos.Combat
{
    /// <summary>For a fighter who leaves a paper figure behind that repeats their last strike.</summary>
    public sealed class DecoyData
    {
        public DecoyData(int wait, int rest, int glide, int warning)
        {
            if (wait < 1) throw new ArgumentOutOfRangeException(nameof(wait), wait, "Must be 1 or more.");
            if (rest < 0) throw new ArgumentOutOfRangeException(nameof(rest), rest, "Must be 0 or more.");
            if (glide < 0) throw new ArgumentOutOfRangeException(nameof(glide), glide, "Must be 0 or more.");
            if (warning < 0 || warning > wait)
                throw new ArgumentOutOfRangeException(nameof(warning), warning, "Must be 0 to the wait.");

            Wait = wait;
            Rest = rest;
            Glide = glide;
            Warning = warning;
        }

        /// <summary>Ticks it only stands there, counted from the one it appears on.</summary>
        public int Wait { get; }

        /// <summary>Ticks after it is gone until the next one can be folded.</summary>
        public int Rest { get; }

        /// <summary>How far the fighter glides away from the opponent while folding it, in millimeters.</summary>
        public int Glide { get; }

        /// <summary>How many of the last ticks of the wait show that it is about to strike.</summary>
        public int Warning { get; }
    }
}
