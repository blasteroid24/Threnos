namespace Threnos.Combat
{
    public enum MatchPhase
    {
        /// <summary>The round is announced and nobody can act yet.</summary>
        Intro,
        Fighting,
        /// <summary>The round is decided. The last move plays to its end.</summary>
        RoundOver,
        MatchOver,
    }
}
