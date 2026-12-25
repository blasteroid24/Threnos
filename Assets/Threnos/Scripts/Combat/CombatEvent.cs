namespace Threnos.Combat
{
    /// <summary>Something that happened this tick, for effects, sound and UI to show.</summary>
    public readonly struct CombatEvent
    {
        public CombatEvent(
            CombatEventKind kind, FighterState by, MoveData move, int frame, int damage = 0, int index = 0,
            bool isByDecoy = false)
        {
            Kind = kind;
            By = by;
            Move = move;
            Frame = frame;
            Damage = damage;
            Index = index;
            IsByDecoy = isByDecoy;
        }

        public CombatEventKind Kind { get; }

        /// <summary>Who did it. What it hits is their opponent.</summary>
        public FighterState By { get; }

        /// <summary>Null when a stored strike fades by itself.</summary>
        public MoveData Move { get; }
        public int Frame { get; }
        public int Damage { get; }

        /// <summary>Which strike or mark in a series, counted from 0.</summary>
        public int Index { get; }

        /// <summary>Whether the fighter's paper decoy hit, and not the fighter.</summary>
        public bool IsByDecoy { get; }
    }
}
