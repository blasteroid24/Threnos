using System;
using System.Collections.Generic;
using Threnos.Combat;
using Threnos.Online;

namespace Threnos.Tests
{
    /// <summary>Two sides that play each other over a made-up bad connection. Each has its own match and knows only its own presses at
    /// once. Remembers what was really pressed and what each side showed, to compare it with a match that was played straight.</summary>
    internal sealed class OnlineMatch
    {
        /// <summary>Long enough after the end that nothing is on its way any more.</summary>
        private const int TicksAfterTheEnd = 90;
        private const int LongestMatch = 60000;

        private readonly SlowLine _toSecond;
        private readonly SlowLine _toFirst;
        private readonly PressPacket _packet = new PressPacket();
        private readonly int _headStart;

        /// <param name="headStart">The first side starts this many ticks before the other one.</param>
        public OnlineMatch(
            FighterData fighter, FighterData opponent, IHands firstHands, IHands secondHands, LineQuality line, int inputDelay, int seed,
            int headStart = 0)
        {
            First = new Player(new RollbackSide(fighter, opponent, isFirst: true, inputDelay), firstHands, inputDelay, isFirst: true);
            Second = new Player(new RollbackSide(opponent, fighter, isFirst: false, inputDelay), secondHands, inputDelay, isFirst: false);
            _toSecond = new SlowLine(line, 2 * seed + 1);
            _toFirst = new SlowLine(line, 2 * seed + 2);
            _headStart = headStart;
        }

        public Player First { get; }
        public Player Second { get; }
        public int Now { get; private set; }
        public int Lost => _toFirst.Lost + _toSecond.Lost;

        /// <summary>The time that passes for both, one tick.</summary>
        public void Step()
        {
            Step(First, _toFirst, _toSecond);
            if (Now >= _headStart) Step(Second, _toSecond, _toFirst);
            Now++;
        }

        /// <returns>False when it never ended.</returns>
        public bool PlayToTheEnd()
        {
            var after = 0;
            while (after < TicksAfterTheEnd && Now < LongestMatch && !IsBroken)
            {
                Step();
                if (First.Side.Match.Phase == MatchPhase.MatchOver && Second.Side.Match.Phase == MatchPhase.MatchOver) after++;
            }

            return after == TicksAfterTheEnd;
        }

        public bool IsBroken => First.Side.Agreement.IsBroken || Second.Side.Agreement.IsBroken;

        private void Step(Player player, SlowLine from, SlowLine to)
        {
            from.Deliver(player.Side, Now);
            player.Step();
            player.Side.Write(_packet);
            to.Send(_packet, Now);
        }

        internal sealed class Player
        {
            private readonly IHands _hands;
            private FighterInput _next;
            private bool _hasNext;

            public Player(RollbackSide side, IHands hands, int inputDelay, bool isFirst)
            {
                Side = side;
                IsFirst = isFirst;
                _hands = hands;
                for (var i = 0; i < inputDelay; i++) Pressed.Add(default);
            }

            public RollbackSide Side { get; }

            /// <summary>In the order of play.</summary>
            public bool IsFirst { get; }

            /// <summary>By the tick on which it counted.</summary>
            public List<FighterInput> Pressed { get; } = new List<FighterInput>();

            /// <summary>Called after every tick that was played, when picture and sound would take theirs.</summary>
            public Action<RollbackSide> Shows { get; set; }

            public int Waited { get; private set; }

            /// <summary>How often ticks were played again, by how many there were.</summary>
            public int[] Jumps { get; } = new int[RollbackSide.MostGuessedTicks + 1];

            public void Step()
            {
                if (!_hasNext) _next = _hands.Press(Side.Match);
                _hasNext = !Side.Advance(_next);
                Jumps[Side.TicksPlayedAgain]++;
                if (_hasNext)
                {
                    Waited++;
                    return;
                }

                Pressed.Add(_next);
                Shows?.Invoke(Side);
            }
        }
    }
}
