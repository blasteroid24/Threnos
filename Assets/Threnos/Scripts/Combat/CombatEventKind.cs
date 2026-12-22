namespace Threnos.Combat
{
    public enum CombatEventKind
    {
        MoveStarted,
        HitLanded,

        /// <summary>A special was asked for without enough power.</summary>
        SpecialRefused,

        MarkBurst,
        FinisherStarted,
        FinisherStrike,
        FinisherBurst,
    }
}
