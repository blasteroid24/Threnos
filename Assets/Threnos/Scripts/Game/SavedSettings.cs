using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>What the player chose, kept on the phone. Every choice is a step from 0, which is off, to the most.</summary>
    internal sealed class SavedSettings
    {
        public const int MostSteps = 4;

        public const string SoundKey = "settings.sound";
        public const string MusicKey = "settings.music";
        public const string ShakeKey = "settings.shake";
        public const string FlashesKey = "settings.flashes";
        public const string VibrationKey = "settings.vibration";
        public const string FighterKey = "settings.fighter";
        public const string ArenaKey = "settings.arena";
        public const string KnowsControlsKey = "knows-controls";
        public const string AreNewKey = "settings.are-new";

        /// <summary>In <see cref="Entry"/>: the version that saved it had one setting for sound and music.</summary>
        private const int NotSaved = -1;

        private int _sound = Read(SoundKey);
        private int _music = Read(PlayerPrefs.HasKey(MusicKey) ? MusicKey : SoundKey);
        private int _shake = Read(ShakeKey);
        private int _flashes = Read(FlashesKey);
        private int _vibration = Read(VibrationKey);
        private int _fighter = ReadPlace(FighterKey);
        private int _arena = ReadPlace(ArenaKey);
        private bool _knowsControls = PlayerPrefs.GetInt(KnowsControlsKey, 0) == 1;

        /// <summary>Everything that can be heard except the music.</summary>
        public int Sound
        {
            get => _sound;
            set
            {
                // Before there were two settings, this one was for both. The music keeps what it had.
                if (!PlayerPrefs.HasKey(MusicKey)) PlayerPrefs.SetInt(MusicKey, _music);
                Write(SoundKey, ref _sound, value);
            }
        }

        public int Music
        {
            get => _music;
            set => Write(MusicKey, ref _music, value);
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

        /// <summary>Whether something was changed since the settings were last saved online.</summary>
        public bool AreNew { get; private set; } = PlayerPrefs.GetInt(AreNewKey) == 1;

        /// <summary>Everything that the player finds again on another phone.</summary>
        public string ToText() => JsonUtility.ToJson(new Entry
        {
            sound = _sound, music = _music, shake = _shake, flashes = _flashes, vibration = _vibration, fighter = _fighter, arena = _arena,
        });

        /// <param name="text">From <see cref="ToText"/>, perhaps by another version of the game.</param>
        public void Take(string text)
        {
            var saved = SavedText.Read<Entry>(text);
            if (saved == null) return;

            (Sound, Shake, Flashes, Vibration) = (saved.sound, saved.shake, saved.flashes, saved.vibration);
            Music = saved.music == NotSaved ? saved.sound : saved.music;
            (Fighter, Arena) = (saved.fighter, saved.arena);
            MarkNew(false);
        }

        /// <summary>This is online now. If something was changed in the meantime, that still is not.</summary>
        public void WereSaved(string text)
        {
            if (text == ToText()) MarkNew(false);
        }

        public static float ShareOf(int steps) => steps / (float)MostSteps;

        // A damaged file must not make the game silent or ten times too loud.
        private static int Read(string key) => Math.Clamp(PlayerPrefs.GetInt(key, MostSteps), 0, MostSteps);

        private static int ReadPlace(string key) => Math.Max(0, PlayerPrefs.GetInt(key, 0));

        private void Write(string key, ref int field, int value) =>
            Save(key, ref field, Math.Clamp(value, 0, MostSteps));

        private void WritePlace(string key, ref int field, int value) =>
            Save(key, ref field, Math.Max(0, value));

        private void Save(string key, ref int field, int value)
        {
            if (value == field) return;

            field = value;
            PlayerPrefs.SetInt(key, field);
            MarkNew(true);
        }

        private void MarkNew(bool areNew)
        {
            AreNew = areNew;
            PlayerPrefs.SetInt(AreNewKey, areNew ? 1 : 0);

            // At once, because a phone may end the app without a warning.
            PlayerPrefs.Save();
        }

        /// <summary>The field names are how it is saved online, so they stay. What an older version did not know yet keeps its value here.</summary>
        [Serializable]
        private sealed class Entry
        {
            public int sound = MostSteps;
            public int music = NotSaved;
            public int shake = MostSteps;
            public int flashes = MostSteps;
            public int vibration = MostSteps;
            public int fighter;
            public int arena;
        }
    }
}
