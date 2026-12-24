namespace Threnos.Tests
{
    /// <summary>The night market train. What only it has is tested in <see cref="ArenaChoiceTests"/>.</summary>
    public sealed class NightMarketTests : ArenaTests
    {
        protected override int Place => 2;
        protected override string Name => "NightMarket";
    }
}
