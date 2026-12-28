using System.Threading.Tasks;
using Threnos.Online;
using Threnos.Services;

namespace Threnos.Tests
{
    /// <summary>Stands in for Unity's services: one room, that has always the same code.</summary>
    internal sealed class MadeUpRooms : IOnlineRooms
    {
        public const string Code = "7KD9QR";

        private readonly ILine _line;

        public MadeUpRooms(ILine line) => _line = line;

        public bool IsClosed { get; private set; }

        /// <summary>Whether a room would be ready to be shown.</summary>
        public bool IsPrepared { get; private set; }

        /// <summary>Whether the game asked for it in time.</summary>
        public bool IsSignedIn { get; private set; }

        public void SignIn() => IsSignedIn = true;

        public void Prepare() => IsPrepared = true;

        public void Forget() => IsPrepared = false;

        public Task<IOpenRoom> CreateAsync() => Task.FromResult<IOpenRoom>(new OpenRoom(this, isCreator: true));

        public Task<IOpenRoom> JoinAsync(string code) => code == Code
            ? Task.FromResult<IOpenRoom>(new OpenRoom(this, isCreator: false))
            : Task.FromException<IOpenRoom>(new RoomException(RoomProblem.NoSuchRoom, null));

        private sealed class OpenRoom : IOpenRoom
        {
            private readonly MadeUpRooms _rooms;

            public OpenRoom(MadeUpRooms rooms, bool isCreator)
            {
                _rooms = rooms;
                IsCreator = isCreator;
            }

            public string Code => MadeUpRooms.Code;
            public bool IsCreator { get; }
            public ILine Line => _rooms._line;

            public void BeginFrame()
            {
            }

            public void EndFrame()
            {
            }

            public Task CloseAsync()
            {
                _rooms.IsClosed = true;
                return Task.CompletedTask;
            }
        }
    }
}
