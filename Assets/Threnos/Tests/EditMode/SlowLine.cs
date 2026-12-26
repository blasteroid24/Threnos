using System.Collections.Generic;
using Threnos.Combat;
using Threnos.Online;

namespace Threnos.Tests
{
    /// <summary>A made-up connection in one direction. Every packet takes a while, some longer than others, so they can overtake each
    /// other, and some never arrive. Time is counted in ticks and chance comes from a seed, so a fault can be played again.</summary>
    internal sealed class SlowLine
    {
        private readonly LineQuality _quality;
        private readonly SeededRandom _random;
        private readonly List<(int Due, PressPacket Packet)> _onTheWay = new List<(int, PressPacket)>();
        private readonly Stack<PressPacket> _unused = new Stack<PressPacket>();

        public SlowLine(LineQuality quality, int seed)
        {
            _quality = quality;
            _random = new SeededRandom(seed);
        }

        public int Sent { get; private set; }
        public int Lost { get; private set; }

        public void Send(PressPacket packet, int now)
        {
            Sent++;
            if (_random.Chance(_quality.LostPercent))
            {
                Lost++;
                return;
            }

            var copy = _unused.Count > 0 ? _unused.Pop() : new PressPacket();
            copy.CopyFrom(packet);
            _onTheWay.Add((now + _quality.Delay + _random.Next(_quality.Unevenness + 1), copy));
        }

        public void Deliver(RollbackSide to, int now)
        {
            for (var i = 0; i < _onTheWay.Count; i++)
            {
                var (due, packet) = _onTheWay[i];
                if (due > now) continue;

                to.Receive(packet);
                _unused.Push(packet);
                _onTheWay.RemoveAt(i--);
            }
        }
    }
}
