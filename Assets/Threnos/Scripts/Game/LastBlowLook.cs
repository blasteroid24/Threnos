namespace Threnos.Game
{
    /// <summary>What <see cref="HitEffects"/> adds to the end of a finisher. New ones go last, because prefabs store the number.</summary>
    internal enum LastBlowLook
    {
        /// <summary>A flash and a ring in the fighter's color, and the marks burst.</summary>
        Burst,

        /// <summary>The fighter brings the whole end along.</summary>
        Nothing,

        /// <summary>A plain glint.</summary>
        Glint,

        /// <summary>A strike of light straight down.</summary>
        StrikeDown,
    }
}
