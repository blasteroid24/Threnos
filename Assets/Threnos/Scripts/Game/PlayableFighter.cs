using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Someone the player can choose: the numbers, the body in the scene, and how the menu speaks of them.</summary>
    [Serializable]
    internal sealed class PlayableFighter
    {
        [SerializeField] private TextAsset _file;
        [SerializeField] private FighterView _view;
        [SerializeField, Tooltip("The same body as a prefab, for the other player. Empty: Echo's, which is this one in other colors.")]
        private FighterView _otherBody;
        [SerializeField, Tooltip("One line for the menu.")] private string _style;
        [SerializeField, Tooltip("The face in the menu.")] private Texture2D _portrait;
        [SerializeField, Tooltip("The light of the specials.")] private Color _light = Color.white;

        public TextAsset File => _file;
        public FighterView View => _view;
        public FighterView OtherBody => _otherBody;
        public string Style => _style;
        public Texture2D Portrait => _portrait;
        public Color Light => _light;
    }
}
