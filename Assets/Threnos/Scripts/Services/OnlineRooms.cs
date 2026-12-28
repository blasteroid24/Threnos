using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using Unity.Services.Qos;
using Unity.Services.Relay;
using UnityEngine;

namespace Threnos.Services
{
    /// <summary>
    /// Opens rooms and enters them with a code. This folder is the only one that knows Unity's services, so that they could be exchanged.
    /// The player is signed in as a guest: nothing about them is asked for, only a number is made up and kept on the device.
    /// </summary>
    public sealed class OnlineRooms : IOnlineRooms
    {
        /// <summary>Kept apart from real players. Before the game is released this has to become "production".</summary>
        private const string EnvironmentName = "development";
        private const int People = 2;

        /// <summary>Unity wants one. Nobody sees it.</summary>
        private const string RoomName = "room";

        /// <summary>The nearest relay of last time. Finding it takes some seconds, and it seldom changes.</summary>
        private const string RegionKey = "online-region";

        private readonly string _guest;
        private readonly StepTimes _times;
        private IUnityServices _services;
        private Task _signingIn;
        private Task<string> _measuring;
        private Task<IOpenRoom> _prepared;
        private int _rooms;

        /// <param name="guest">Only for tests: another guest beside the one of this device, such as "b".</param>
        /// <param name="note">Only for us: is told how long each step took.</param>
        public OnlineRooms(string guest = null, Action<string> note = null)
        {
            _guest = guest;
            _times = new StepTimes(note);
        }

        public async void SignIn()
        {
            if (Application.internetReachability == NetworkReachability.NotReachable) return;

            try
            {
                await SignInAsync();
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
            var room = await _times.Take("Opening the room", _services.GetLobbyService().CreateLobbyAsync(RoomName, People, options));

            // It is there when the line is laid.
            _ = NearestRegionAsync();
            return Open(room.Id, room.LobbyCode, isCreator: true, () => _services.GetMultiplayerService()
                .ReconnectToSessionAsync(room.Id, new ReconnectSessionOptions { Type = NextType() }));
        });

        /// <exception cref="RoomException">It did not work, and why.</exception>
        public Task<IOpenRoom> JoinAsync(string code) => Try(async () =>
        {
            var options = new JoinSessionOptions { Type = NextType() };
            var session = await _times.Take(
                "Entering the friend's room", _services.GetMultiplayerService().JoinSessionByCodeAsync(code, options));
            return Open(session.Id, session.Code, isCreator: false, () => Task.FromResult(session));
        });

        private OpenRoom Open(string id, string code, bool isCreator, Func<Task<ISession>> enter) =>
            new OpenRoom(id, code, isCreator, enter, _services.GetRelayService(), _services.GetLobbyService(), RegionAsync, _times);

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
                await SignInAsync();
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
            exception is SessionException or RequestFailedException or ServicesInitializationException;

        /// <summary>Whoever comes while it is going on waits for the same one.</summary>
        private Task SignInAsync() => _signingIn = _signingIn is { IsCompleted: false } ? _signingIn : SignInNowAsync();

        private async Task SignInNowAsync()
        {
            _services ??= _guest == null ? UnityServices.Instance : UnityServices.CreateServices(_guest);
            if (_services.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions().SetEnvironmentName(EnvironmentName);
                if (_guest != null) options.SetProfile(_guest);
                await _services.InitializeAsync(options);
            }

            var authentication = _services.GetAuthenticationService();
            if (!authentication.IsSignedIn) await _times.Take("Signing in", authentication.SignInAnonymouslyAsync());
        }

        /// <returns>Null when it could not be found out. Unity chooses one then.</returns>
        private Task<string> NearestRegionAsync() =>
            _measuring = _measuring != null && (!_measuring.IsCompleted || _measuring.Result != null) ? _measuring : MeasureRegion();

        private async Task<string> MeasureRegion()
        {
            try
            {
                var regions = await _times.Take("Finding the nearest relay", _services.GetQosService().GetSortedRelayQosResultsAsync(null));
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

            for (var cause = exception; cause != null; cause = cause.InnerException)
            {
                if (cause is not RequestFailedException failed) continue;
                if (failed.ErrorCode is CommonErrorCodes.TransportError or CommonErrorCodes.Timeout) return RoomProblem.NoInternet;
                if (failed.ErrorCode == CommonErrorCodes.TooManyRequests) return RoomProblem.TooManyTries;
            }

            return exception.Message.Contains("full", StringComparison.OrdinalIgnoreCase) ? RoomProblem.RoomIsFull : RoomProblem.Unknown;
        }
    }
}
