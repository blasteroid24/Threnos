using Threnos.Game;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Remembers what the person at this computer had chosen, because tests change the same saved settings.</summary>
    internal sealed class KeptSettings
    {
        private static readonly string[] Keys =
        {
            SavedSettings.SoundKey, SavedSettings.ShakeKey, SavedSettings.FlashesKey, SavedSettings.VibrationKey,
            SavedSettings.FighterKey, SavedSettings.ArenaKey, SavedSettings.KnowsControlsKey,
            SavedSettings.AreNewKey, SavedProgress.NameKey, SavedProgress.NameIsNewKey, SavedProgress.OwnIsNewKey,
        };

        private static readonly string[] TextKeys =
        {
            SavedProgress.OwnKey, SavedProgress.OthersKey, SavedProgress.DeviceKey, SavedProgress.AccountKey,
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

        /// <summary>As on another phone.</summary>
        public void StartOver()
        {
            foreach (var key in Keys) PlayerPrefs.DeleteKey(key);
            foreach (var key in TextKeys) PlayerPrefs.DeleteKey(key);
        }

        public void PutBack()
        {
            for (var i = 0; i < Keys.Length; i++)
            {
                if (_values[i].HasValue) PlayerPrefs.SetInt(Keys[i], _values[i].Value);
                else PlayerPrefs.DeleteKey(Keys[i]);
            }

            for (var i = 0; i < TextKeys.Length; i++)
            {
                if (_texts[i] != null) PlayerPrefs.SetString(TextKeys[i], _texts[i]);
                else PlayerPrefs.DeleteKey(TextKeys[i]);
            }

            PlayerPrefs.Save();
        }
    }
}
