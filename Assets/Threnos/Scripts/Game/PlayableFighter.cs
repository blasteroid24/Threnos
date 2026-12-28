using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Someone the player can choose: the numbers, where the body lies, and how the menu speaks of them.</summary>
    [Serializable]
    internal sealed class PlayableFighter
    {
        [SerializeField] private TextAsset _file;
        [SerializeField, Tooltip("A scene of the build that holds nothing but the body.")] private string _scene;
        [SerializeField, Tooltip("The same for the other player, when that body has other colors. Empty: it is the same one.")]
        private string _otherScene;
        [SerializeField, Tooltip("One line for the menu.")] private string _style;
        [SerializeField, Tooltip("The face in the menu.")] private Texture2D _portrait;
        [SerializeField, Tooltip("The light of the specials.")] private Color _light = Color.white;

        public TextAsset File => _file;
        public string Scene => _scene;
        public string OtherScene => string.IsNullOrEmpty(_otherScene) ? _scene : _otherScene;
        public string Style => _style;
        public Texture2D Portrait => _portrait;
        public Color Light => _light;
    }
}
