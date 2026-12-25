using System;

namespace Threnos.Combat
{
    /// <summary>How a fighter's paper bomb behaves. Times are in ticks, distances in millimeters. What its burst does is written on the
    /// move that sets it off.</summary>
    public sealed class BombData
    {
        public BombData(int fuse, int floorFuse, int rest, int glide, int warning)
        {
            if (fuse < 1) throw new ArgumentOutOfRangeException(nameof(fuse), fuse, "Must be 1 or more.");
            if (floorFuse < 1) throw new ArgumentOutOfRangeException(nameof(floorFuse), floorFuse, "Must be 1 or more.");
            if (rest < 0) throw new ArgumentOutOfRangeException(nameof(rest), rest, "Must be 0 or more.");
            if (glide < 0) throw new ArgumentOutOfRangeException(nameof(glide), glide, "Must be 0 or more.");
            if (warning < 1 || warning > Math.Min(fuse, floorFuse))
                throw new ArgumentOutOfRangeException(nameof(warning), warning, "Must be 1 or more, and end with the fuse.");

            Fuse = fuse;
            FloorFuse = floorFuse;
            Rest = rest;
            Glide = glide;
            Warning = warning;
        }

        /// <summary>From the tick it sticks to somebody until it bursts by itself.</summary>
        public int Fuse { get; }

        /// <summary>The same for one that met nobody and lies on the floor.</summary>
        public int FloorFuse { get; }

        /// <summary>From a burst until the next one can be thrown.</summary>
        public int Rest { get; }

        /// <summary>How far its fighter slides back while throwing it.</summary>
        public int Glide { get; }

        /// <summary>Whoever holds back this close to the burst guards.</summary>
        public int Warning { get; }
    }
}
