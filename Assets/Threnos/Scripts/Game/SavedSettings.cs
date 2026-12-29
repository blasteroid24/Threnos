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
        public const string FighterKey = "settings.fighter-name";
        public const string ArenaKey = "settings.arena-name";

        /// <summary>Until version 0.1: the place in the list, as a number.</summary>
        public const string OldFighterKey = "settings.fighter";
        public const string OldArenaKey = "settings.arena";
        public const string KnowsControlsKey = "knows-controls";
        public const string AreNewKey = "settings.are-new";

        /// <summary>In <see cref="Entry"/>: the version that saved it had one setting for sound and music.</summary>
        private const int NotSaved = -1;

        /// <summary>Who stood where while a choice was saved as a place. Only for reading those, so newcomers do not belong here.</summary>
        private static readonly string[] OldFighters =
            { "marrow-quill", "vesper-lune", "tamsin-rook", "isolde-kray", "bako-thorne", "oriel-dace" };

        private static readonly string[] OldArenas = { "BellFoundry", "Amphitheater", "NightMarket" };

        private int _sound = Read(SoundKey);
        private int _music = Read(PlayerPrefs.HasKey(MusicKey) ? MusicKey : SoundKey);
        private int _shake = Read(ShakeKey);
        private int _flashes = Read(FlashesKey);
        private int _vibration = Read(VibrationKey);
        private string _fighter = ReadName(FighterKey, OldFighterKey, OldFighters);
        private string _arena = ReadName(ArenaKey, OldArenaKey, OldArenas);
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

        /// <summary>The name of the chosen fighter's file. Empty before the first choice, and perhaps somebody this version does not have.</summary>
        public string Fighter
        {
            get => _fighter;
            set => WriteName(FighterKey, ref _fighter, value);
        }

        /// <summary>The name of the chosen arena's scene, with the same exceptions.</summary>
        public string Arena
        {
            get => _arena;
            set => WriteName(ArenaKey, ref _arena, value);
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
            sound = _sound, music = _music, shake = _shake, flashes = _flashes, vibration = _vibration,
            fighterName = _fighter, arenaName = _arena, fighter = PlaceOf(_fighter, OldFighters), arena = PlaceOf(_arena, OldArenas),
        });

        /// <param name="text">From <see cref="ToText"/>, perhaps by another version of the game.</param>
        public void Take(string text)
        {
            var saved = SavedText.Read<Entry>(text);
            if (saved == null) return;

            (Sound, Shake, Flashes, Vibration) = (saved.sound, saved.shake, saved.flashes, saved.vibration);
            Music = saved.music == NotSaved ? saved.sound : saved.music;
            Fighter = string.IsNullOrEmpty(saved.fighterName) ? NameAt(saved.fighter, OldFighters) : saved.fighterName;
            Arena = string.IsNullOrEmpty(saved.arenaName) ? NameAt(saved.arena, OldArenas) : saved.arenaName;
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

        private static string ReadName(string key, string oldKey, string[] oldNames)
        {
            if (PlayerPrefs.HasKey(key)) return PlayerPrefs.GetString(key);
            return PlayerPrefs.HasKey(oldKey) ? NameAt(PlayerPrefs.GetInt(oldKey), oldNames) : string.Empty;
        }

        private static string NameAt(int place, string[] oldNames) =>
            place >= 0 && place < oldNames.Length ? oldNames[place] : string.Empty;

        /// <summary>For an older version on another phone. It gets the first one for whoever it cannot know.</summary>
        private static int PlaceOf(string name, string[] oldNames) => Math.Max(0, Array.IndexOf(oldNames, name));

        private void Write(string key, ref int field, int value)
        {
            value = Math.Clamp(value, 0, MostSteps);
            if (value == field) return;

            field = value;
            PlayerPrefs.SetInt(key, field);
            MarkNew(true);
        }

        private void WriteName(string key, ref string field, string value)
        {
            if (value == field) return;

            field = value;
            PlayerPrefs.SetString(key, field);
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
            public string fighterName;
            public string arenaName;

            /// <summary>Places, as older versions know them.</summary>
            public int fighter;
            public int arena;
        }
    }
}
