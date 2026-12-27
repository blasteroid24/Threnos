using System.Threading.Tasks;

namespace Threnos.Services
{
    /// <summary>Opens rooms and enters them with a code.</summary>
    public interface IOnlineRooms
    {
        /// <exception cref="RoomException">It did not work, and why.</exception>
        Task<IOpenRoom> CreateAsync();

        /// <exception cref="RoomException">It did not work, and why.</exception>
        Task<IOpenRoom> JoinAsync(string code);
    }
}
