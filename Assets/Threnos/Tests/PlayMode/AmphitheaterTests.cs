namespace Threnos.Tests
{
    /// <summary>The drowned amphitheater. What only it has is tested in <see cref="ArenaChoiceTests"/>.</summary>
    public sealed class AmphitheaterTests : ArenaTests
    {
        protected override int Place => 1;
        protected override string Name => "Amphitheater";
    }
}
