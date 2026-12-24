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
        };

        private readonly int?[] _values = new int?[Keys.Length];

        /// <param name="knowsControls">Whether the test plays someone who has already seen the controls page.</param>
        public KeptSettings(bool knowsControls)
        {
            for (var i = 0; i < Keys.Length; i++)
            {
                if (PlayerPrefs.HasKey(Keys[i])) _values[i] = PlayerPrefs.GetInt(Keys[i]);
                PlayerPrefs.DeleteKey(Keys[i]);
            }

            PlayerPrefs.SetInt(SavedSettings.KnowsControlsKey, knowsControls ? 1 : 0);
        }

        public void PutBack()
        {
            for (var i = 0; i < Keys.Length; i++)
            {
                if (_values[i].HasValue) PlayerPrefs.SetInt(Keys[i], _values[i].Value);
                else PlayerPrefs.DeleteKey(Keys[i]);
            }

            PlayerPrefs.Save();
        }
    }
}
