using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using Unity.Services.Multiplayer;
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

        private readonly string _guest;
        private IUnityServices _services;

        /// <param name="guest">Only for tests: another guest beside the one of this device, such as "b".</param>
        public OnlineRooms(string guest = null) => _guest = guest;

        /// <exception cref="RoomException">It did not work, and why.</exception>
        public Task<IOpenRoom> CreateAsync() => Try(async (service, line) =>
        {
            var options = new SessionOptions { MaxPlayers = People, IsPrivate = true }.WithRelayNetwork().WithNetworkHandler(line);
            return await service.CreateSessionAsync(options);
        });

        /// <exception cref="RoomException">It did not work, and why.</exception>
        public Task<IOpenRoom> JoinAsync(string code) => Try(async (service, line) =>
            await service.JoinSessionByCodeAsync(code, new JoinSessionOptions().WithNetworkHandler(line)));

        private async Task<IOpenRoom> Try(Func<IMultiplayerService, RelayLine, Task<ISession>> enter)
        {
            if (Application.internetReachability == NetworkReachability.NotReachable) throw new RoomException(RoomProblem.NoInternet, null);

            try
            {
                await SignIn();
                var line = new RelayLine();
                return new OpenRoom(await enter(_services.GetMultiplayerService(), line), line);
            }
            catch (Exception exception) when (exception is SessionException or RequestFailedException or ServicesInitializationException)
            {
                var problem = ProblemOf(exception);
                Debug.LogWarning($"No room: {problem}. {exception.GetType().Name}: {exception.Message}");
                throw new RoomException(problem, exception);
            }
        }

        private async Task SignIn()
        {
            _services ??= _guest == null ? UnityServices.Instance : UnityServices.CreateServices(_guest);
            if (_services.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions().SetEnvironmentName(EnvironmentName);
                if (_guest != null) options.SetProfile(_guest);
                await _services.InitializeAsync(options);
            }

            var authentication = _services.GetAuthenticationService();
            if (!authentication.IsSignedIn) await authentication.SignInAnonymouslyAsync();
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
