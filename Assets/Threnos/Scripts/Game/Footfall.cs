namespace Threnos.Game
{
    /// <summary>A foot that comes down on this tick and should be heard.</summary>
    internal enum Footfall
    {
        None,
        Step,
        /// <summary>The end of a dash.</summary>
        Landing,
    }
}
