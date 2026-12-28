using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Threnos.Online;
using Threnos.Services;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Brings the player's name, matches and settings online and back. The phone has everything itself, so nothing here is waited for:
    /// whatever did not work is tried again the next time the menu is shown.
    /// </summary>
    internal sealed class AccountPlay
    {
        public const string NameText = "name";
        public const string SettingsText = "settings";

        /// <summary>Followed by the name of the phone.</summary>
        public const string RecordPrefix = "record-";

        private readonly SavedSettings _settings;
        private readonly Texts _texts;
        private Task<IReadOnlyDictionary<string, string>> _loading;
        private Task _saving;
        private Task _running;
        private (int Name, string Own, string Settings) _sent;
        private bool _hasLoaded;
        private bool _isAway;

        public AccountPlay(IPlayerAccount account, SavedSettings settings, PhoneMark mark, Texts texts)
        {
            Progress = new SavedProgress(mark);
            Account = account;
            _settings = settings;
            _texts = texts;
        }

        /// <summary>Unity's services. Tests put their own in.</summary>
        public IPlayerAccount Account { private get; set; }

        public SavedProgress Progress { get; }

        /// <summary>Null while the player is not signed in.</summary>
        public string Number => Account.Number;

        /// <summary>Whether everything on this phone is online too.</summary>
        public bool IsSaved => _hasLoaded && Number == Progress.Account && !HasNews;

        public bool OffersGoogle => Account.OffersGoogle;

        public bool IsWithGoogle => Account.IsWithGoogle;

        /// <summary>Until it is over, the player has to stay on the page.</summary>
        public AccountErrand Errand { get; private set; }

        public bool IsBusy => Errand != AccountErrand.None;

        /// <summary>How the last errand ended, or an empty text.</summary>
        public string Message { get; private set; } = string.Empty;

        /// <summary>The player has just deleted their account or signed out, so they are not signed in again before they want something online.</summary>
        public bool IsGone => _isAway && Number == null;

        private bool HasNews => Progress.NameIsNew || Progress.OwnIsNew || _settings.AreNew;

        /// <summary>The menu is shown. Asks nothing when nothing has changed.</summary>
        public void Save()
        {
            if (IsGone || IsSaved || IsBusy || _loading != null || _saving != null) return;

            _loading = Account.LoadAsync();
        }

        /// <param name="errand">Deleting takes everything online and everything on this phone, except how loud it is and the like. Signing
        /// out saves everything first, and then this phone begins anew.</param>
        /// <returns>False when there is another one still.</returns>
        public bool Begin(AccountErrand errand)
        {
            if (IsBusy) return false;

            Errand = errand;
            Message = string.Empty;
            return true;
        }

        public void ForgetMessage() => Message = string.Empty;

        /// <summary>Call once per rendered frame.</summary>
        /// <param name="mayChange">Whether what comes from another phone may be used now. Not during a fight.</param>
        /// <returns>Whether something is different now, perhaps the settings too.</returns>
        public bool Advance(bool mayChange)
        {
            if (_running != null) return _running.IsCompleted && FinishErrand();
            if (_saving != null) return _saving.IsCompleted && FinishSaving();
            if (_loading != null) return _loading.IsCompleted && (mayChange || IsBusy) && FinishLoading();

            // Not before the rest is done, or it could save something again that was just deleted.
            return IsBusy && Run();
        }

        private bool Run()
        {
            _running = Errand switch
            {
                AccountErrand.Delete => Account.DeleteAsync(),
                AccountErrand.UseGoogle => Account.UseGoogleAsync(),
                AccountErrand.SignOut when IsSaved => Task.CompletedTask,
                _ => null,
            };
            if (_running == null) _loading = Account.LoadAsync();
            return true;
        }

        private bool FinishLoading()
        {
            var loading = _loading;
            _loading = null;
            if (!HasWorked(loading, out var problem)) return Errand == AccountErrand.SignOut && Fail(problem);

            // It would be another player's in a moment, or nobody's.
            if (Errand is AccountErrand.Delete or AccountErrand.UseGoogle) return false;

            Take(loading.Result);
            return true;
        }

        private void Take(IReadOnlyDictionary<string, string> online)
        {
            // Somebody else's data is on this phone, or nobody's. What they have online is worth more than what a new phone made up.
            var isOther = Number != Progress.Account;
            var name = NameIn(online);
            var takesName = name.HasValue && (isOther || !Progress.NameIsNew);
            RaiseRestored(online);
            Progress.Take(Number, takesName ? name : null, OthersIn(online));
            var hasSettings = online.TryGetValue(SettingsText, out var settings);
            var takesSettings = hasSettings && (isOther || !_settings.AreNew);
            if (takesSettings) _settings.Take(settings);
            _hasLoaded = true;

            var texts = new Dictionary<string, string>();
            _sent = (Progress.Name, Progress.OwnText, _settings.ToText());
            if (!takesName) texts.Add(NameText, _sent.Name.ToString(CultureInfo.InvariantCulture));
            if (!takesSettings) texts.Add(SettingsText, _sent.Settings);
            if (Progress.HasOwn) AddRecord(texts, online, Progress.Device, _sent.Own);
            foreach (var record in Progress.Restored) AddRecord(texts, online, record.Key, record.Value.ToText());
            if (texts.Count > 0) _saving = Account.SaveAsync(texts);
            else WereSaved();
        }

        private bool FinishSaving()
        {
            var saving = _saving;
            _saving = null;
            if (HasWorked(saving, out var problem))
            {
                WereSaved();
                return true;
            }

            _hasLoaded = false;
            if (Errand == AccountErrand.SignOut) Fail(problem);
            return true;
        }

        private void WereSaved()
        {
            Progress.WereSaved(_sent.Name, _sent.Own);
            _settings.WereSaved(_sent.Settings);
        }

        private bool FinishErrand()
        {
            var (running, errand) = (_running, Errand);
            _running = null;

            // Also after a fault: Google's account may be another player than the guest who was here.
            _hasLoaded = false;
            if (!HasWorked(running, out var problem))
            {
                Fail(problem);
                if (errand == AccountErrand.UseGoogle) Save();
                return true;
            }

            Errand = AccountErrand.None;
            if (errand == AccountErrand.UseGoogle)
            {
                Message = _texts["account.signed-in"];
                Save();
                return true;
            }

            if (errand == AccountErrand.SignOut) Account.SignOut();
            Message = _texts[errand == AccountErrand.SignOut ? "account.signed-out" : "deletion.done"];
            Progress.Begin();
            _isAway = true;
            return true;
        }

        private bool Fail(AccountProblem problem)
        {
            Errand = AccountErrand.None;
            Message = problem switch
            {
                AccountProblem.NoInternet => _texts["problem.no-internet"],
                AccountProblem.NoGoogle => _texts["problem.no-google"],
                AccountProblem.Cancelled => string.Empty,
                _ => _texts["problem.other"],
            };
            return true;
        }

        /// <summary>The services have logged what they expect to happen now and then. Anything else is a fault in the code.</summary>
        private static bool HasWorked(Task task, out AccountProblem problem)
        {
            problem = AccountProblem.Unknown;
            if (task.IsCompletedSuccessfully) return true;

            var cause = task.Exception?.InnerException;
            if (cause is AccountException account) problem = account.Problem;
            else Debug.LogException(cause ?? new TaskCanceledException(task));
            return false;
        }

        private static int? NameIn(IReadOnlyDictionary<string, string> online) =>
            online.TryGetValue(NameText, out var text) && int.TryParse(text, out var name) && PlayerNames.Has(name) ? name : null;

        private static void AddRecord(Dictionary<string, string> texts, IReadOnlyDictionary<string, string> online, string device, string text)
        {
            online.TryGetValue(RecordPrefix + device, out var before);
            if (text != before) texts.Add(RecordPrefix + device, text);
        }

        private void RaiseRestored(IReadOnlyDictionary<string, string> online)
        {
            foreach (var device in new List<string>(Progress.Restored.Keys))
                if (online.TryGetValue(RecordPrefix + device, out var text)) Progress.RaiseRestored(device, MatchRecord.From(text));
        }

        private MatchRecord OthersIn(IReadOnlyDictionary<string, string> online)
        {
            var others = new MatchRecord();
            foreach (var text in online)
            {
                if (!text.Key.StartsWith(RecordPrefix, StringComparison.Ordinal)) continue;

                var device = text.Key.Substring(RecordPrefix.Length);
                if (device != Progress.Device && !Progress.Restored.ContainsKey(device)) others.Add(MatchRecord.From(text.Value));
            }

            return others;
        }
    }
}
