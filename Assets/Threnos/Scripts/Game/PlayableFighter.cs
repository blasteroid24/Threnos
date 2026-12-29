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
        [SerializeField, Tooltip("The same body in its second colors, for the other side when both play this fighter.")]
        private string _otherScene;
        [SerializeField, Tooltip("The face in the menu.")] private Texture2D _portrait;
        [SerializeField, Tooltip("On the versus screen, looking to the right, on nothing.")] private Texture2D _versusPicture;
        [SerializeField, Tooltip("The same in the second colors.")] private Texture2D _otherVersusPicture;
        [SerializeField, Tooltip("Their power, behind them on the versus screen.")] private Texture2D _versusBackdrop;
        [SerializeField, Tooltip("Above the notes of the move list. Empty: only words.")] private VisualTreeAsset _notePicture;
        [SerializeField, Tooltip("The light of the specials.")] private Color _light = Color.white;
        [SerializeField, Tooltip("The same in the second colors.")] private Color _otherLight = Color.white;

        public TextAsset File => _file;
        public TextAsset Habits => _habits;
        public string Scene => _scene;
        public string OtherScene => _otherScene;

        /// <summary>One line for the menu.</summary>
        public string StyleKey => _file.name + ".style";

        public Texture2D Portrait => _portrait;
        public Texture2D VersusPicture => _versusPicture;
        public Texture2D OtherVersusPicture => _otherVersusPicture;
        public Texture2D VersusBackdrop => _versusBackdrop;
        public VisualTreeAsset NotePicture => _notePicture;
        public Color Light => _light;
        public Color OtherLight => _otherLight;
    }
}
