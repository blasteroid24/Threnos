namespace Threnos.Tests
{
    /// <summary>How bad a made-up connection is, one way. A tick is 16.7 ms.</summary>
    internal readonly struct LineQuality
    {
        /// <param name="unevenness">A packet takes up to this many ticks longer.</param>
        public LineQuality(int delay, int unevenness, int lostPercent)
        {
            Delay = delay;
            Unevenness = unevenness;
            LostPercent = lostPercent;
        }

        public int Delay { get; }
        public int Unevenness { get; }
        public int LostPercent { get; }
    }
}
