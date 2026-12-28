using Threnos.Combat;

namespace Threnos.Tests
{
    /// <summary>The computer opponent on one side of a match between two people. It plays more like a person than chance does.</summary>
    internal sealed class EchoHands : IHands
    {
        private readonly OpponentMind _mind;
        private readonly bool _playsFighter;
        private int _round;

        /// <param name="mind">With the habits of the fighter it plays.</param>
        public EchoHands(MindData mind, int seed, bool playsFighter)
        {
            _mind = new OpponentMind(mind, seed);
            _playsFighter = playsFighter;
        }

        public FighterInput Press(Match match)
        {
            var self = _playsFighter ? match.Fight.Fighter : match.Fight.Opponent;
            if (_round == 0) _mind.Meet(self);
            if (match.Round != _round) _mind.Forget(self);
            _round = match.Round;
            return match.Phase == MatchPhase.Fighting ? _mind.Decide(self) : default;
        }
    }
}
