using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using Unity.Services.Qos;
using Unity.Services.Relay;
using UnityEngine;

namespace Threnos.Services
{
    /// <summary>
    /// Opens rooms and enters them with a code. This folder is the only one that knows Unity's services, so that they could be exchanged.
    /// </summary>
    public sealed class OnlineRooms : IOnlineRooms
    {
        private const int People = 2;

        /// <summary>Unity wants one. Nobody sees it.</summary>
        private const string RoomName = "room";

        /// <summary>The nearest relay of last time. Finding it takes some seconds, and it seldom changes.</summary>
        private const string RegionKey = "online-region";

        private readonly UnityGuest _guest;
        private readonly StepTimes _times;
        private Task<string> _measuring;
        private Task<IOpenRoom> _prepared;
        private int _rooms;

        /// <param name="guest">Only for tests: another guest beside the one of this device, such as "b".</param>
        /// <param name="note">Only for us: is told how long each step took.</param>
        public OnlineRooms(string guest = null, Action<string> note = null) : this(new UnityGuest(guest, note))
        {
        }

        public OnlineRooms(UnityGuest guest)
        {
            _guest = guest;
            _times = guest.Times;
        }

        public async void SignIn()
        {
            if (Application.internetReachability == NetworkReachability.NotReachable) return;

            try
            {
                await _guest.SignInAsync();
            }
            catch (Exception exception) when (IsExpected(exception))
            {
                Debug.LogWarning($"Not signed in yet: {exception.GetType().Name}: {exception.Message}");
            }
        }

        public void Prepare()
        {
            if (!IsUsable(_prepared)) _prepared = OpenAsync();
        }

        public void Forget()
        {
            if (_prepared != null) CloseWhenOpen(_prepared);
            _prepared = null;
        }

        /// <exception cref="RoomException">It did not work, and why.</exception>
        public Task<IOpenRoom> CreateAsync()
        {
            var room = IsUsable(_prepared) ? _prepared : OpenAsync();
            _prepared = null;
            return _times.Take("From CREATE to the code", room);
        }

        /// <summary>Whether it is on its way or open.</summary>
        private static bool IsUsable(Task<IOpenRoom> room) =>
            room != null && (!room.IsCompleted || (room.IsCompletedSuccessfully && room.Result.Line.IsOpen));

        private static async void CloseWhenOpen(Task<IOpenRoom> opening)
        {
            try
            {
                var open = await opening;
                await open.CloseAsync();
            }
            catch (RoomException)
            {
                // There is no room to close. Why was logged when it failed.
            }
        }

        private Task<IOpenRoom> OpenAsync() => Try(async () =>
        {
            // One question is enough for a code. Unity's CreateSessionAsync asks several more before it says it, and all of them only
            // matter once a friend comes.
            var options = new CreateLobbyOptions { IsPrivate = true };
            var room = await _times.Take("Opening the room", _guest.Services.GetLobbyService().CreateLobbyAsync(RoomName, People, options));

            // It is there when the line is laid.
            _ = NearestRegionAsync();
            return Open(room.Id, room.LobbyCode, isCreator: true, () => _guest.Services.GetMultiplayerService()
                .ReconnectToSessionAsync(room.Id, new ReconnectSessionOptions { Type = NextType() }));
        });

        /// <exception cref="RoomException">It did not work, and why.</exception>
        public Task<IOpenRoom> JoinAsync(string code) => Try(async () =>
        {
            var options = new JoinSessionOptions { Type = NextType() };
            var session = await _times.Take(
                "Entering the friend's room", _guest.Services.GetMultiplayerService().JoinSessionByCodeAsync(code, options));
            return Open(session.Id, session.Code, isCreator: false, () => Task.FromResult(session));
        });

        private OpenRoom Open(string id, string code, bool isCreator, Func<Task<ISession>> enter) =>
            new OpenRoom(id, code, isCreator, enter, _guest.Services.GetRelayService(), _guest.Services.GetLobbyService(), RegionAsync, _times);

        /// <summary>Unity allows one room of a type, and the last one may still be closing.</summary>
        private string NextType() => $"room-{++_rooms}";

        private async Task<string> RegionAsync()
        {
            var last = PlayerPrefs.GetString(RegionKey);
            return last.Length > 0 ? last : await NearestRegionAsync();
        }

        private async Task<IOpenRoom> Try(Func<Task<IOpenRoom>> enter)
        {
            if (Application.internetReachability == NetworkReachability.NotReachable) throw new RoomException(RoomProblem.NoInternet, null);

            try
            {
                await _guest.SignInAsync();
                return await enter();
            }
            catch (Exception exception) when (IsExpected(exception))
            {
                var problem = ProblemOf(exception);
                Debug.LogWarning($"No room: {problem}. {exception.GetType().Name}: {exception.Message}");
                throw new RoomException(problem, exception);
            }
        }

        private static bool IsExpected(Exception exception) =>
            exception is SessionException || UnityGuest.IsExpected(exception);

        /// <returns>Null when it could not be found out. Unity chooses one then.</returns>
        private Task<string> NearestRegionAsync() =>
            _measuring = _measuring != null && (!_measuring.IsCompleted || _measuring.Result != null) ? _measuring : MeasureRegion();

        private async Task<string> MeasureRegion()
        {
            try
            {
                var regions = await _times.Take("Finding the nearest relay", _guest.Services.GetQosService().GetSortedRelayQosResultsAsync(null));
                if (regions.Count == 0) return null;

                PlayerPrefs.SetString(RegionKey, regions[0].Region);
                PlayerPrefs.Save();
                return regions[0].Region;
            }
            catch (Exception exception)
            {
                // Unity throws whatever its web request threw. A room works without it, only from farther away.
                Debug.LogWarning($"The nearest relay was not found: {exception.GetType().Name}: {exception.Message}");
                return null;
            }
        }

        private static RoomProblem ProblemOf(Exception exception)
        {
            if (exception is SessionException session)
            {
                switch (session.Error)
                {
                    case SessionError.SessionNotFound:
                    case SessionError.SessionDeleted:
                    case SessionError.InvalidSessionIdentifier:
                    case SessionError.InvalidParameter:
                    case SessionError.AllocationNotFound:
                        return RoomProblem.NoSuchRoom;
                    case SessionError.RateLimitExceeded:
                        return RoomProblem.TooManyTries;
                    case SessionError.NetworkSetupFailed:
                    case SessionError.QoSMeasurementFailed:
                        return RoomProblem.NoInternet;
                }
            }

            if (exception is LobbyServiceException lobby)
            {
                switch (lobby.Reason)
                {
                    case LobbyExceptionReason.RateLimited:
                        return RoomProblem.TooManyTries;
                    case LobbyExceptionReason.NetworkError:
                    case LobbyExceptionReason.RequestTimeOut:
                    case LobbyExceptionReason.GatewayTimeout:
                        return RoomProblem.NoInternet;
                }
            }

            if (UnityGuest.IsConnectionFault(exception)) return RoomProblem.NoInternet;

            for (var cause = exception; cause != null; cause = cause.InnerException)
            {
                if (cause is not RequestFailedException failed) continue;
                if (failed.ErrorCode == CommonErrorCodes.TooManyRequests) return RoomProblem.TooManyTries;
            }

            return exception.Message.Contains("full", StringComparison.OrdinalIgnoreCase) ? RoomProblem.RoomIsFull : RoomProblem.Unknown;
        }
    }
}
