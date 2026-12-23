namespace Threnos.Combat
{
    public enum CombatEventKind
    {
        MoveStarted,
        HitLanded,

        /// <summary>A strike met a guard. Its damage is the little that comes through.</summary>
        HitBlocked,

        /// <summary>A special was asked for without enough power.</summary>
        SpecialRefused,

        MarkBurst,
        FinisherStarted,
        FinisherStrike,
        FinisherBurst,
    }
}
