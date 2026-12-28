using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Someone the player can choose: the numbers, where the body lies, and the pictures. The words are in the table of texts, under the name of
    /// the file.</summary>
    [Serializable]
    internal sealed class PlayableFighter
    {
        [SerializeField] private TextAsset _file;
        [SerializeField, Tooltip("What the computer likes to do with this fighter.")] private TextAsset _habits;
        [SerializeField, Tooltip("A scene of the build that holds nothing but the body.")] private string _scene;
        [SerializeField, Tooltip("The same for the other player, when that body has other colors. Empty: it is the same one.")]
        private string _otherScene;
        [SerializeField, Tooltip("The face in the menu.")] private Texture2D _portrait;
        [SerializeField, Tooltip("Above the notes of the move list. Empty: only words.")] private VisualTreeAsset _notePicture;
        [SerializeField, Tooltip("The light of the specials.")] private Color _light = Color.white;

        public TextAsset File => _file;
        public TextAsset Habits => _habits;
        public string Scene => _scene;
        public string OtherScene => string.IsNullOrEmpty(_otherScene) ? _scene : _otherScene;

        /// <summary>One line for the menu.</summary>
        public string StyleKey => _file.name + ".style";

        public Texture2D Portrait => _portrait;
        public VisualTreeAsset NotePicture => _notePicture;
        public Color Light => _light;
    }
}
