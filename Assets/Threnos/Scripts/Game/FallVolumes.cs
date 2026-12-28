namespace Threnos.Game
{
    /// <summary>How loud the common sounds of a fall are. A throw or a lightning brings a sound of its own, and all of them at once
    /// would crackle.</summary>
    internal readonly struct FallVolumes
    {
        public static readonly FallVolumes Whole = new(FightSounds.FallVolume, FightSounds.FallWeightVolume);
        public static readonly FallVolumes None = default;

        public FallVolumes(float floor, float weight)
        {
            Floor = floor;
            Weight = weight;
        }

        /// <summary>The body on the floor of the arena.</summary>
        public float Floor { get; }

        /// <summary>The thud under it.</summary>
        public float Weight { get; }

        public FallVolumes WithoutWeight => new(Floor, 0f);
    }
}
