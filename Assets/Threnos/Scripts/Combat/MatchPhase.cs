namespace Threnos.Combat
{
    public enum MatchPhase
    {
        /// <summary>Before the first round: both walk in and take their stance. Nobody can act yet.</summary>
        Entrance,
        /// <summary>The round is announced and nobody can act yet.</summary>
        Intro,
        Fighting,
        /// <summary>The round is decided. The last move plays to its end.</summary>
        RoundOver,
        MatchOver,
    }
}
