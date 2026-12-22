using System;

namespace Threnos.Combat
{
    /// <summary>Every direction is the fighter's own: forward is toward the opponent, left is their left hand.</summary>
    [Flags]
    public enum FighterButtons
    {
        None = 0,
        Forward = 1 << 0,
        Back = 1 << 1,
        Down = 1 << 2,
        SidestepLeft = 1 << 3,
        SidestepRight = 1 << 4,
        Light = 1 << 5,
        Heavy = 1 << 6,
        Palm = 1 << 7,
        Guard = 1 << 8,
        Special1 = 1 << 9,
        Special2 = 1 << 10,
        Special3 = 1 << 11,

        Attacks = Light | Heavy | Palm | Special1 | Special2 | Special3,
        Sidesteps = SidestepLeft | SidestepRight,
    }
}
