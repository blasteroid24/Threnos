namespace Threnos.Combat
{
    public enum FighterAction
    {
        Idle,
        WalkForward,
        WalkBack,
        Sidestep,
        Guard,
        Attack,

        /// <summary>The finisher has connected and plays to its end by itself.</summary>
        Finisher,
    }
}
