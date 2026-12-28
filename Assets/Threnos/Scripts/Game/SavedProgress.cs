using System;
using Threnos.Online;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The player's name and their matches, kept on the phone, so that everything works without the internet. Each phone counts only its
    /// own matches and saves them online under its own name. Two phones of one player can so never overwrite each other, and a match that
    /// is sent twice still counts once.
    /// </summary>
    internal sealed class SavedProgress
    {
        public const string NameKey = "progress.name";
        public const string NameIsNewKey = "progress.name-is-new";
        public const string OwnKey = "progress.own";
        public const string OwnIsNewKey = "progress.own-is-new";
        public const string OthersKey = "progress.others";
        public const string DeviceKey = "progress.device";
        public const string AccountKey = "progress.account";

        private MatchRecord _own = MatchRecord.From(PlayerPrefs.GetString(OwnKey));
        private MatchRecord _others = MatchRecord.From(PlayerPrefs.GetString(OthersKey));

        public SavedProgress()
        {
            Name = PlayerPrefs.GetInt(NameKey, -1);
            Device = PlayerPrefs.GetString(DeviceKey);
            Account = PlayerPrefs.GetString(AccountKey);
            NameIsNew = PlayerPrefs.GetInt(NameIsNewKey) == 1;
            OwnIsNew = PlayerPrefs.GetInt(OwnIsNewKey) == 1;
            if (!PlayerNames.Has(Name) || Device.Length == 0) Begin();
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

        /// <summary>The matches of all phones of this player.</summary>
        public MatchRecord Total()
        {
            var total = new MatchRecord();
            total.Add(_own);
            total.Add(_others);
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

        /// <summary>What was found online.</summary>
        /// <param name="name">Null to keep the one of this phone.</param>
        /// <param name="others">The matches of the player's other phones.</param>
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
            (_own, _others) = (new MatchRecord(), new MatchRecord());
            (Name, Device, Account) = (AnyName(), Guid.NewGuid().ToString("N"), string.Empty);
            (NameIsNew, OwnIsNew) = (false, false);
            Save();
        }

        private static int AnyName() => UnityEngine.Random.Range(0, PlayerNames.Count);

        private void Save()
        {
            PlayerPrefs.SetInt(NameKey, Name);
            PlayerPrefs.SetInt(NameIsNewKey, NameIsNew ? 1 : 0);
            PlayerPrefs.SetString(OwnKey, OwnText);
            PlayerPrefs.SetInt(OwnIsNewKey, OwnIsNew ? 1 : 0);
            PlayerPrefs.SetString(OthersKey, _others.ToText());
            PlayerPrefs.SetString(DeviceKey, Device);
            PlayerPrefs.SetString(AccountKey, Account);

            // At once, because a phone may end the app without a warning.
            PlayerPrefs.Save();
        }
    }
}
