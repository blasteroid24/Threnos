using System.Threading.Tasks;

namespace Threnos.Services
{
    /// <summary>
    /// Where the device shows a player's achievements. The game decides who has reached what and may tell it as often as it likes:
    /// nothing is ever taken back or counted twice.
    /// </summary>
    public interface IAchievements
    {
        /// <summary>Whether this device has such a place.</summary>
        bool AreOffered { get; }

        /// <summary>Those that are reached at once.</summary>
        void Unlock(string[] ids);

        /// <summary>Those with steps.</summary>
        /// <param name="steps">For each of <paramref name="ids"/> how many are done by now, at least 1.</param>
        void Raise(string[] ids, int[] steps);

        /// <summary>Opens the page with all of them, and asks the player to sign in there if they are not.</summary>
        /// <returns>False when the player did not sign in.</returns>
        /// <exception cref="AccountException">It did not work.</exception>
        Task<bool> ShowAsync();
    }
}
