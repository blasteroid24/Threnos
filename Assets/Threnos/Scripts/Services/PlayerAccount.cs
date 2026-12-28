using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Internal;
using Unity.Services.CloudSave.Models.Data.Player;
using Unity.Services.Core;
using UnityEngine;

namespace Threnos.Services
{
    /// <summary>The player's account at Unity: Authentication knows who they are, Cloud Save keeps their texts.</summary>
    public sealed class PlayerAccount : IPlayerAccount
    {
        private readonly UnityGuest _guest;

        public PlayerAccount(UnityGuest guest) => _guest = guest;

        public string Number => _guest.IsSignedIn ? _guest.Services.GetAuthenticationService().PlayerId : null;

        public bool OffersGoogle => GoogleAccounts.AreOffered;

        public bool IsWithGoogle =>
            _guest.IsSignedIn && _guest.Services.GetAuthenticationService().PlayerInfo?.GetGoogleId() != null;

        private IPlayerDataService Data => _guest.Services.GetCloudSaveService().Data.Player;

        public Task<IReadOnlyDictionary<string, string>> LoadAsync() => Try(async () =>
        {
            var items = await _guest.Times.Take("Loading the saved data", Data.LoadAllAsync());
            var texts = new Dictionary<string, string>();
            foreach (var item in items) texts.Add(item.Key, item.Value.Value.GetAs<string>());
            return (IReadOnlyDictionary<string, string>)texts;
        });

        public Task SaveAsync(IReadOnlyDictionary<string, string> texts) => Try(async () =>
        {
            var items = new Dictionary<string, object>();
            foreach (var text in texts) items.Add(text.Key, text.Value);
            await _guest.Times.Take("Saving", Data.SaveAsync(items));
            return true;
        });

        public Task DeleteAsync() => Try(async () =>
        {
            await DeleteNowAsync();
            GoogleAccounts.Forget();
            return true;
        });

        public Task UseGoogleAsync() => Try(async () =>
        {
            var authentication = _guest.Services.GetAuthenticationService();

            // Signing in need not tell which accounts belong to the player. Only a guest may be deleted below, so Unity is asked.
            await authentication.GetPlayerInfoAsync();
            if (IsWithGoogle) return true;

            var token = await GoogleAccounts.AskAsync();
            try
            {
                await authentication.LinkWithGoogleAsync(token);
            }
            catch (AuthenticationException exception) when (exception.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked)
            {
                // Otherwise the guest would stay at Unity for ever, and nobody could reach it.
                await DeleteNowAsync();
                await authentication.SignInWithGoogleAsync(token);
            }

            return true;
        });

        public void SignOut()
        {
            if (!IsWithGoogle) throw new InvalidOperationException("Nobody could find this player again.");

            _guest.Services.GetAuthenticationService().SignOut(clearCredentials: true);
            GoogleAccounts.Forget();
        }

        private async Task DeleteNowAsync()
        {
            // First, because nobody could reach it any more without the account. Deleting the account leaves it where it is.
            await Data.DeleteAllAsync(new DeleteAllOptions());
            await _guest.Services.GetAuthenticationService().DeleteAccountAsync();
        }

        private async Task<T> Try<T>(Func<Task<T>> ask)
        {
            if (Application.internetReachability == NetworkReachability.NotReachable) throw new AccountException(AccountProblem.NoInternet, null);

            try
            {
                await _guest.SignInAsync();
                return await ask();
            }
            catch (Exception exception) when (UnityGuest.IsExpected(exception))
            {
                var problem = IsConnectionFault(exception) ? AccountProblem.NoInternet : AccountProblem.Unknown;
                Debug.LogWarning($"The account: {problem}. {exception.GetType().Name}: {exception.Message}");
                throw new AccountException(problem, exception);
            }
        }

        private static bool IsConnectionFault(Exception exception) => UnityGuest.IsConnectionFault(exception) ||
            exception is CloudSaveException { Reason: CloudSaveExceptionReason.NoInternetConnection or CloudSaveExceptionReason.ServiceUnavailable };
    }
}
