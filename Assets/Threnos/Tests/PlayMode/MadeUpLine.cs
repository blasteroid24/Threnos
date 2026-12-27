using System.Collections.Generic;
using Threnos.Online;

namespace Threnos.Tests
{
    /// <summary>One end of a perfect connection inside this computer.</summary>
    internal sealed class MadeUpLine : ILine
    {
        private readonly Queue<byte[]> _arrived = new Queue<byte[]>();
        private MadeUpLine _otherEnd;

        public bool IsOpen { get; set; } = true;

        public static (MadeUpLine One, MadeUpLine Other) Pair()
        {
            var (one, other) = (new MadeUpLine(), new MadeUpLine());
            (one._otherEnd, other._otherEnd) = (other, one);
            return (one, other);
        }

        public void Send(byte[] bytes, int count) => _otherEnd._arrived.Enqueue(bytes[..count]);

        public int Receive(byte[] into)
        {
            if (!_arrived.TryDequeue(out var bytes)) return 0;

            bytes.CopyTo(into, 0);
            return bytes.Length;
        }
    }
}
