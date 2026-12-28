using System.Collections.Generic;
using System.Threading.Tasks;

namespace Threnos.Services
{
    /// <summary>What is kept online about the player: short texts, each under a name of its own.</summary>
    public interface IPlayerAccount
    {
        /// <summary>The number that says who the player is. Null while they are not signed in.</summary>
        string Number { get; }

        /// <summary>Whether the player can sign in with Google on this device.</summary>
        bool OffersGoogle { get; }

        /// <summary>Whether they have. Then they find everything again on another phone. A guest does not.</summary>
        bool IsWithGoogle { get; }

        /// <summary>Signs the player in first, if that was not done yet.</summary>
        /// <exception cref="AccountException">It did not work, and why.</exception>
        Task<IReadOnlyDictionary<string, string>> LoadAsync();

        /// <summary>Texts that are not in <paramref name="texts"/> stay as they are.</summary>
        /// <exception cref="AccountException">It did not work, and why.</exception>
        Task SaveAsync(IReadOnlyDictionary<string, string> texts);

        /// <summary>Everything that was saved, and then the account itself. It cannot be taken back. When only the first half worked,
        /// calling it again does the rest.</summary>
        /// <exception cref="AccountException">It did not work, and why.</exception>
        Task DeleteAsync();

        /// <summary>Asks for a Google account. If it is new here, the guest gets it. If a player belongs to it already, the guest is deleted
        /// and that player is signed in; what is on the phone is not touched.</summary>
        /// <exception cref="AccountException">It did not work, and why.</exception>
        Task UseGoogleAsync();

        /// <summary>The phone forgets who the player is. A guest would be lost, so it is only for players with a Google account.</summary>
        void SignOut();
    }
}
