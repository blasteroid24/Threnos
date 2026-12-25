namespace Threnos.Combat
{
    /// <summary>What a move does besides its own hit.</summary>
    public enum MoveEffect
    {
        None,

        /// <summary>Ends behind the opponent.</summary>
        PassThrough,

        /// <summary>Sets off the opponent's marks, one after another.</summary>
        Detonate,

        /// <summary>Starts the fighter's finisher.</summary>
        Finisher,

        /// <summary>Needs a stored strike, spends it, and deals its damage on top of its own. It takes the place of another
        /// move on the same button.</summary>
        Return,

        /// <summary>Hits nobody. A strike that meets it while it is active is stored instead, and the attacker reels.</summary>
        Catch,

        /// <summary>Throws the lantern on its chain.</summary>
        Cast,

        /// <summary>Swings the lantern without letting go of it.</summary>
        Lash,

        /// <summary>Blows fire through the lantern.</summary>
        Flare,

        /// <summary>Sends the iron plates out and back. Whoever is in the air is dragged along; feet on the floor hold.</summary>
        Recall,

        /// <summary>A leap that ends with both boots on the target, and then on the floor, where the current goes off.</summary>
        DeadDrop,

        /// <summary>The plates line up as two rails and fire the fighter along them, knee first.</summary>
        Railshot,

        /// <summary>Takes hold of the target. A guard does not help, but nobody who reels, guards a strike or falls can be grabbed, and
        /// a strike that lands on the same tick wins.</summary>
        Grab,

        /// <summary>Hits nobody by itself, but throws rocks that fly on alone: one for each of its hits.</summary>
        Rocks,

        /// <summary>Hits nobody by itself. Throws the paper bomb, and the fighter slides back.</summary>
        Toss,

        /// <summary>Pulls the paper bomb open at once. Its numbers are those of the burst, also when the bomb goes off by itself. While
        /// one is out, it takes the place of another move on the same button.</summary>
        Burst,

        /// <summary>Sends sharp sheets of paper out on a gust.</summary>
        Blades,
    }
}
