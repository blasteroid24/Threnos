using System.Collections.Generic;
using System.Threading.Tasks;
using Threnos.Services;

namespace Threnos.Tests
{
    /// <summary>Stands in for what Unity keeps about players, and for the player's one Google account. It answers at once, or when the test
    /// says so.</summary>
    internal sealed class MadeUpAccount : IPlayerAccount
    {
        public const string FirstNumber = "made-up-player";

        private readonly List<TaskCompletionSource<bool>> _waiting = new List<TaskCompletionSource<bool>>();
        private readonly Dictionary<string, Dictionary<string, string>> _players = new Dictionary<string, Dictionary<string, string>>();
        private readonly Dictionary<string, string> _nobody = new Dictionary<string, string>();
        private string _googlePlayer;
        private int _guests;

        /// <summary>What is online for the player who is signed in.</summary>
        public Dictionary<string, string> Texts
        {
            get
            {
                if (Number == null) return _nobody;
                if (!_players.ContainsKey(Number)) _players[Number] = new Dictionary<string, string>();
                return _players[Number];
            }
        }

        public string Number { get; set; }

        public bool OffersGoogle => true;

        public bool IsWithGoogle => Number != null && Number == _googlePlayer;

        /// <summary>Whether every question fails, as without the internet.</summary>
        public bool IsAway { get; set; }

        /// <summary>Whether answers wait for <see cref="Answer"/>.</summary>
        public bool IsSlow { get; set; }

        /// <summary>Whether the player closes Google's list without choosing.</summary>
        public bool IsGoogleClosed { get; set; }

        public int Loads { get; private set; }
        public int Saves { get; private set; }

        public async Task<IReadOnlyDictionary<string, string>> LoadAsync()
        {
            Loads++;
            await Ask();
            return new Dictionary<string, string>(Texts);
        }

        public async Task SaveAsync(IReadOnlyDictionary<string, string> texts)
        {
            Saves++;
            await Ask();
            foreach (var text in texts) Texts[text.Key] = text.Value;
        }

        public async Task DeleteAsync()
        {
            await Ask();
            if (IsWithGoogle) _googlePlayer = null;
            _players.Remove(Number);
            Number = null;
        }

        public async Task UseGoogleAsync()
        {
            await Ask();
            if (IsGoogleClosed) throw new AccountException(AccountProblem.Cancelled, null);
            if (_googlePlayer != null) _players.Remove(Number);
            Number = _googlePlayer ??= Number;
        }

        public void SignOut() => Number = null;

        /// <summary>The next one who asks is a new guest, as on another phone.</summary>
        public void ForgetThePhone() => Number = null;

        /// <summary>To everything that was asked so far.</summary>
        public void Answer()
        {
            var waiting = _waiting.ToArray();
            _waiting.Clear();
            foreach (var one in waiting) one.SetResult(true);
        }

        private async Task Ask()
        {
            if (IsAway) throw new AccountException(AccountProblem.NoInternet, null);

            Number ??= _guests++ == 0 ? FirstNumber : FirstNumber + _guests;
            if (!IsSlow) return;

            var answer = new TaskCompletionSource<bool>();
            _waiting.Add(answer);
            await answer.Task;
        }
    }
}
