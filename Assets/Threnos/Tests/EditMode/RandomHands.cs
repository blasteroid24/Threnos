using Threnos.Combat;

namespace Threnos.Tests
{
    /// <summary>Presses at random, whatever happens.</summary>
    internal sealed class RandomHands : IHands
    {
        private readonly RandomPresses _presses;

        public RandomHands(FighterData fighter, int seed) => _presses = new RandomPresses(fighter, seed);

        public FighterInput Press(Match match) => _presses.Next();
    }
}
