using Threnos.Combat;

namespace Threnos.Tests
{
    /// <summary>Somebody who plays one side of a made-up online match and sees only what this side shows.</summary>
    internal interface IHands
    {
        FighterInput Press(Match match);
    }
}
