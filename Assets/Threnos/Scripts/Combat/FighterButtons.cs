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
        Special = 1 << 8,

        /// <summary>Not buttons to press: the fight reads them out of a direction flicked twice.</summary>
        DashForward = 1 << 9,
        DashBack = 1 << 10,

        Directions = Forward | Back | Down,
        Attacks = Light | Heavy | Palm | Special,
        Sidesteps = SidestepLeft | SidestepRight,
        Dashes = DashForward | DashBack,
    }
}
