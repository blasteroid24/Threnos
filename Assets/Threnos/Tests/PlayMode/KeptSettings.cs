using System;
using Threnos.Game;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Remembers what the person at this computer had chosen, because tests change the same saved settings.</summary>
    internal sealed class KeptSettings
    {
        private static readonly string[] Keys =
        {
            SavedSettings.SoundKey, SavedSettings.MusicKey, SavedSettings.ShakeKey, SavedSettings.FlashesKey, SavedSettings.VibrationKey,
            SavedSettings.OldFighterKey, SavedSettings.OldArenaKey, SavedSettings.KnowsControlsKey,
            SavedSettings.AreNewKey, SavedProgress.NameKey, SavedProgress.NameIsNewKey, SavedProgress.OwnIsNewKey,
        };

        private static readonly string[] TextKeys =
        {
            SavedProgress.OwnKey, SavedProgress.OthersKey, SavedProgress.DeviceKey, SavedProgress.AccountKey,
            SavedProgress.RestoredKey, SavedSettings.FighterKey, SavedSettings.ArenaKey,
        };

        private readonly int?[] _values = new int?[Keys.Length];
        private readonly string[] _texts = new string[TextKeys.Length];

        /// <param name="knowsControls">Whether the test plays someone who has already seen the controls page.</param>
        public KeptSettings(bool knowsControls)
        {
            for (var i = 0; i < Keys.Length; i++)
            {
                if (PlayerPrefs.HasKey(Keys[i])) _values[i] = PlayerPrefs.GetInt(Keys[i]);
                PlayerPrefs.DeleteKey(Keys[i]);
            }

            for (var i = 0; i < TextKeys.Length; i++)
            {
                if (PlayerPrefs.HasKey(TextKeys[i])) _texts[i] = PlayerPrefs.GetString(TextKeys[i]);
                PlayerPrefs.DeleteKey(TextKeys[i]);
            }

            PlayerPrefs.SetInt(SavedSettings.KnowsControlsKey, knowsControls ? 1 : 0);
        }

        /// <summary>What Android or Apple would keep in a backup now.</summary>
        /// <returns>Puts it back, as on a phone that is set up from the backup.</returns>
        public static Action BackUp()
        {
            var values = Array.ConvertAll(Keys, key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : (int?)null);
            var texts = Array.ConvertAll(TextKeys, key => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null);
            return () => Write(values, texts);
        }

        /// <summary>As on another phone.</summary>
        public void StartOver()
        {
            foreach (var key in Keys) PlayerPrefs.DeleteKey(key);
            foreach (var key in TextKeys) PlayerPrefs.DeleteKey(key);
        }

        public void PutBack()
        {
            Write(_values, _texts);
            PlayerPrefs.Save();
        }

        private static void Write(int?[] values, string[] texts)
        {
            for (var i = 0; i < Keys.Length; i++)
            {
                if (values[i].HasValue) PlayerPrefs.SetInt(Keys[i], values[i].Value);
                else PlayerPrefs.DeleteKey(Keys[i]);
            }

            for (var i = 0; i < TextKeys.Length; i++)
            {
                if (texts[i] != null) PlayerPrefs.SetString(TextKeys[i], texts[i]);
                else PlayerPrefs.DeleteKey(TextKeys[i]);
            }
        }
    }
}
