using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>What the player chose, kept on the phone. Every choice is a step from 0, which is off, to the most.</summary>
    internal sealed class SavedSettings
    {
        public const int MostSteps = 4;

        public const string SoundKey = "settings.sound";
        public const string ShakeKey = "settings.shake";
        public const string FlashesKey = "settings.flashes";
        public const string VibrationKey = "settings.vibration";
        public const string FighterKey = "settings.fighter";
        public const string ArenaKey = "settings.arena";
        public const string KnowsControlsKey = "knows-controls";

        private int _sound = Read(SoundKey);
        private int _shake = Read(ShakeKey);
        private int _flashes = Read(FlashesKey);
        private int _vibration = Read(VibrationKey);
        private int _fighter = ReadPlace(FighterKey);
        private int _arena = ReadPlace(ArenaKey);
        private bool _knowsControls = PlayerPrefs.GetInt(KnowsControlsKey, 0) == 1;

        public int Sound
        {
            get => _sound;
            set => Write(SoundKey, ref _sound, value);
        }

        public int Shake
        {
            get => _shake;
            set => Write(ShakeKey, ref _shake, value);
        }

        public int Flashes
        {
            get => _flashes;
            set => Write(FlashesKey, ref _flashes, value);
        }

        public int Vibration
        {
            get => _vibration;
            set => Write(VibrationKey, ref _vibration, value);
        }

        /// <summary>The chosen fighter's place in the list of fighters.</summary>
        public int Fighter
        {
            get => _fighter;
            set => WritePlace(FighterKey, ref _fighter, value);
        }

        /// <summary>The chosen arena's place in the list of arenas.</summary>
        public int Arena
        {
            get => _arena;
            set => WritePlace(ArenaKey, ref _arena, value);
        }

        /// <summary>Whether the controls page was read before a fight.</summary>
        public bool KnowsControls
        {
            get => _knowsControls;
            set
            {
                _knowsControls = value;
                PlayerPrefs.SetInt(KnowsControlsKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static float ShareOf(int steps) => steps / (float)MostSteps;

        // A damaged file must not make the game silent or ten times too loud.
        private static int Read(string key) => Math.Clamp(PlayerPrefs.GetInt(key, MostSteps), 0, MostSteps);

        private static int ReadPlace(string key) => Math.Max(0, PlayerPrefs.GetInt(key, 0));

        private static void Write(string key, ref int field, int value) =>
            Save(key, ref field, Math.Clamp(value, 0, MostSteps));

        private static void WritePlace(string key, ref int field, int value) =>
            Save(key, ref field, Math.Max(0, value));

        private static void Save(string key, ref int field, int value)
        {
            field = value;
            PlayerPrefs.SetInt(key, field);

            // At once, because a phone may end the app without a warning.
            PlayerPrefs.Save();
        }
    }
}
