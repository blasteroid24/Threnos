namespace Threnos.Online
{
    /// <summary>A connection to one other device. Packets can get lost, overtake each other and arrive twice.</summary>
    public interface ILine
    {
        /// <summary>False when it is known to be cut. A line that only went silent can still be open.</summary>
        bool IsOpen { get; }

        /// <param name="bytes">Read at once, so it can be reused afterwards.</param>
        void Send(byte[] bytes, int count);

        /// <summary>The next packet that has arrived, if there is one.</summary>
        /// <returns>How many bytes it has. 0 when there is none, or none that fits.</returns>
        int Receive(byte[] into);
    }
}
