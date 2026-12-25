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

        /// <summary>A part of the fighter's stone broke off. By the one who lost it; the index counts the parts from 0.</summary>
        ArmorBroken,

        /// <summary>A rock left the hand. The index says which one of the move.</summary>
        RockThrown,

        /// <summary>A paper bomb left the hand. By the one who threw it, like everything a bomb does.</summary>
        BombThrown,

        /// <summary>The bomb sticks to the opponent.</summary>
        BombStuck,

        /// <summary>The bomb met nobody and lies on the floor.</summary>
        BombLanded,

        /// <summary>The bomb burst. The move is the one with the numbers of the burst; whether it hit somebody is an event of its own.</summary>
        BombBurst,

        /// <summary>The bomb fell apart without a burst: a finisher or the end of a round came first.</summary>
        BombLost,
    }
}
