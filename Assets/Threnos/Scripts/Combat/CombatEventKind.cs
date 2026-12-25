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

        /// <summary>A paper decoy stands. By the one who folded it, like everything a decoy does; the move is the fold.</summary>
        DecoyFolded,

        /// <summary>The fighter and the decoy have traded places.</summary>
        DecoySwapped,

        /// <summary>The decoy begins to repeat the move.</summary>
        DecoyStarted,

        /// <summary>The decoy is gone: its strike is over, or its fighter was hit. The move is the one it copied, or null.</summary>
        DecoyCrumpled,

        /// <summary>The opponent's move went through the decoy.</summary>
        DecoyTorn,
    }
}
