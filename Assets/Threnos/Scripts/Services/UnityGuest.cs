using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Core.Environments;

namespace Threnos.Services
{
    /// <summary>
    /// The player at Unity's services, as a guest: nothing about them is asked for, only a number is made up and kept on the device.
    /// Rooms and saved data share one of these, so that both belong to the same player.
    /// </summary>
    public sealed class UnityGuest
    {
        /// <summary>Kept apart from real players. Before the game is released this has to become "production".</summary>
        private const string EnvironmentName = "development";

        private readonly string _name;
        private Task _signingIn;

        /// <param name="name">Only for tests: another guest beside the one of this device, such as "b".</param>
        /// <param name="note">Only for us: is told how long each step took.</param>
        public UnityGuest(string name = null, Action<string> note = null)
        {
            _name = name;
            Times = new StepTimes(note);
        }

        internal StepTimes Times { get; }

        /// <summary>Null before <see cref="SignInAsync"/>.</summary>
        internal IUnityServices Services { get; private set; }

        internal bool IsSignedIn =>
            Services is { State: ServicesInitializationState.Initialized } && Services.GetAuthenticationService().IsSignedIn;

        /// <summary>Whoever comes while it is going on waits for the same one.</summary>
        internal Task SignInAsync() => _signingIn = _signingIn is { IsCompleted: false } ? _signingIn : SignInNowAsync();

        /// <summary>Whether something like this happens to everybody now and then, and is no fault in the code.</summary>
        internal static bool IsExpected(Exception exception) => exception is RequestFailedException or ServicesInitializationException;

        internal static bool IsConnectionFault(Exception exception)
        {
            for (var cause = exception; cause != null; cause = cause.InnerException)
                if (cause is RequestFailedException { ErrorCode: CommonErrorCodes.TransportError or CommonErrorCodes.Timeout }) return true;
            return false;
        }

        private async Task SignInNowAsync()
        {
            Services ??= _name == null ? UnityServices.Instance : UnityServices.CreateServices(_name);
            if (Services.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions().SetEnvironmentName(EnvironmentName);
                if (_name != null) options.SetProfile(_name);
                await Services.InitializeAsync(options);
            }

            var authentication = Services.GetAuthenticationService();
            if (!authentication.IsSignedIn) await Times.Take("Signing in", authentication.SignInAnonymouslyAsync());
        }
    }
}
