using System;
using System.Collections.Generic;
using Threnos.Online;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The player's name and their matches, kept on the phone, so that everything works without the internet. Each phone counts only its
    /// own matches and saves them online under its own name. Two phones of one player can so never overwrite each other, and a match that
    /// is sent twice still counts once. A phone that was set up from a backup takes a new name, because the backup may be older than what
    /// is online, and the phone it came from may still be in use.
    /// </summary>
    internal sealed class SavedProgress
    {
        public const string NameKey = "progress.name";
        public const string NameIsNewKey = "progress.name-is-new";
        public const string OwnKey = "progress.own";
        public const string OwnIsNewKey = "progress.own-is-new";
        public const string OthersKey = "progress.others";
        public const string RestoredKey = "progress.restored";
        public const string DeviceKey = "progress.device";
        public const string AccountKey = "progress.account";

        private readonly PhoneMark _mark;
        private MatchRecord _own = MatchRecord.From(PlayerPrefs.GetString(OwnKey));
        private MatchRecord _others = MatchRecord.From(PlayerPrefs.GetString(OthersKey));

        private PhoneRecords _restored = PhoneRecords.From(PlayerPrefs.GetString(RestoredKey));

        public SavedProgress(PhoneMark mark)
        {
            _mark = mark;
            Name = PlayerPrefs.GetInt(NameKey, -1);
            Device = PlayerPrefs.GetString(DeviceKey);
            Account = PlayerPrefs.GetString(AccountKey);
            NameIsNew = PlayerPrefs.GetInt(NameIsNewKey) == 1;
            OwnIsNew = PlayerPrefs.GetInt(OwnIsNewKey) == 1;
            if (!PlayerNames.Has(Name) || Device.Length == 0) Begin();
            else if (!_mark.IsOf(Device)) ComeFromBackup();
        }

        /// <summary>A place in <see cref="PlayerNames"/>.</summary>
        public int Name { get; private set; }

        /// <summary>Whether the name was changed since it was last saved online.</summary>
        public bool NameIsNew { get; private set; }

        /// <summary>Whether there were matches on this phone since they were last saved online.</summary>
        public bool OwnIsNew { get; private set; }

        /// <summary>Made up for this installation of the game. It says nothing about the phone.</summary>
        public string Device { get; private set; }

        /// <summary>The number of the player whose data was last loaded. Empty before the first time.</summary>
        public string Account { get; private set; }

        /// <summary>The matches of this phone.</summary>
        public string OwnText => _own.ToText();

        public bool HasOwn => !_own.IsEmpty;

        /// <summary>The matches of earlier phones that came here in a backup, by the names of these phones.</summary>
        public IReadOnlyDictionary<string, MatchRecord> Restored => _restored.All;

        /// <summary>The matches of all phones of this player.</summary>
        public MatchRecord Total()
        {
            var total = new MatchRecord();
            total.Add(_own);
            total.Add(_others);
            foreach (var record in _restored.All.Values) total.Add(record);
            return total;
        }

        /// <param name="fighter">The name of the fighter's file.</param>
        public void CountMatch(string fighter, bool againstFriend, bool isWon)
        {
            _own.Count(fighter, againstFriend, isWon);
            OwnIsNew = true;
            Save();
        }

        public void Rename()
        {
            Name = AnyName();
            NameIsNew = true;
            Save();
        }

        /// <summary>What was found online under the name of a phone in <see cref="Restored"/>.</summary>
        public void RaiseRestored(string device, MatchRecord online) => _restored.Raise(device, online);

        /// <summary>What was found online.</summary>
        /// <param name="name">Null to keep the one of this phone.</param>
        /// <param name="others">The matches of the player's other phones, without those in <see cref="Restored"/>.</param>
        public void Take(string account, int? name, MatchRecord others)
        {
            Account = account;
            _others = others;
            if (name.HasValue) (Name, NameIsNew) = (name.Value, false);
            Save();
        }

        /// <summary>These are online now. What was changed in the meantime still is not.</summary>
        public void WereSaved(int name, string ownText)
        {
            if (name == Name) NameIsNew = false;
            if (ownText == OwnText) OwnIsNew = false;
            Save();
        }

        /// <summary>As if the game had just been installed.</summary>
        public void Begin()
        {
            (_own, _others, _restored) = (new MatchRecord(), new MatchRecord(), new PhoneRecords());
            (Name, Account) = (AnyName(), string.Empty);
            (NameIsNew, OwnIsNew) = (false, false);
            NameThePhone();
        }

        private void ComeFromBackup()
        {
            if (HasOwn)
            {
                _restored.Raise(Device, _own);
                _own = new MatchRecord();
                OwnIsNew = true;
            }

            NameThePhone();
        }

        private void NameThePhone()
        {
            Device = Guid.NewGuid().ToString("N");
            Save();

            // Last: if the app ends before this, the next start only does the same again.
            _mark.Write(Device);
        }

        private static int AnyName() => UnityEngine.Random.Range(0, PlayerNames.Count);

        private void Save()
        {
            PlayerPrefs.SetInt(NameKey, Name);
            PlayerPrefs.SetInt(NameIsNewKey, NameIsNew ? 1 : 0);
            PlayerPrefs.SetString(OwnKey, OwnText);
            PlayerPrefs.SetInt(OwnIsNewKey, OwnIsNew ? 1 : 0);
            PlayerPrefs.SetString(OthersKey, _others.ToText());
            PlayerPrefs.SetString(RestoredKey, _restored.ToText());
            PlayerPrefs.SetString(DeviceKey, Device);
            PlayerPrefs.SetString(AccountKey, Account);

            // At once, because a phone may end the app without a warning.
            PlayerPrefs.Save();
        }
    }
}
