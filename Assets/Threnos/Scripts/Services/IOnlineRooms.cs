using System.Threading.Tasks;

namespace Threnos.Services
{
    /// <summary>Opens rooms and enters them with a code.</summary>
    public interface IOnlineRooms
    {
        /// <summary>Signs the player in as a guest, so that this is already done when they want a room. Call it early. It never fails:
        /// whatever did not work is tried again when it is needed.</summary>
        void SignIn();

        /// <summary>Opens a room in advance, because that takes some seconds. Call it when the player comes to the page for it. It never
        /// fails: whatever did not work is tried again when it is needed.</summary>
        void Prepare();

        /// <summary>The player will not open a room now, so the one that was prepared is closed.</summary>
        void Forget();

        /// <exception cref="RoomException">It did not work, and why.</exception>
        Task<IOpenRoom> CreateAsync();

        /// <exception cref="RoomException">It did not work, and why.</exception>
        Task<IOpenRoom> JoinAsync(string code);
    }
}
