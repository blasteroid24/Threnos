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

        /// <summary>A guarded or caught strike was kept by its target. The damage is what they hold now.</summary>
        HitStored,

        /// <summary>A stored strike faded, or was knocked out of the fighter by a clean hit.</summary>
        StoredHitLost,

        /// <summary>A strike met a catching move. By the one who caught it.</summary>
        HitCaught,
    }
}
