using System;

namespace Threnos.Game
{
    /// <summary>The motor in a phone.</summary>
    internal interface IBuzzer : IDisposable
    {
        /// <param name="slot">The number to play it by later.</param>
        /// <param name="amplitude">1 to 255.</param>
        void Prepare(int slot, int milliseconds, int amplitude);

        void Play(int slot);
    }
}
