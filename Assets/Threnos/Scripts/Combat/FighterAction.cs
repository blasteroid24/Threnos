namespace Threnos.Combat
{
    public enum FighterAction
    {
        Idle,
        WalkForward,
        WalkBack,
        Sidestep,

        /// <summary>A burst toward the opponent. It cannot guard, so it is a risk.</summary>
        DashForward,
        DashBack,
        Guard,
        Attack,

        /// <summary>The finisher has connected and plays to its end by itself.</summary>
        Finisher,

        /// <summary>Reeling from a hit, and unable to act.</summary>
        HitStun,

        /// <summary>Kicked off the floor: cannot act, and can be hit again until the floor comes.</summary>
        Airborne,

        /// <summary>Holding the guard against a strike that just met it. More strikes are blocked too.</summary>
        BlockStun,

        /// <summary>Held by the opponent's finisher.</summary>
        Caught,

        /// <summary>On the floor: beaten, or getting up again after a finisher.</summary>
        Down,
    }
}
