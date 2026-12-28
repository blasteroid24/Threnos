using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A place the player can choose: its scene, and its picture. Its words are in the table of texts, under the name of the scene.</summary>
    [Serializable]
    internal sealed class PlayableArena
    {
        [SerializeField, Tooltip("A scene of the build that holds nothing but the place and its ArenaLook.")]
        private string _scene;
        [SerializeField, Tooltip("The small picture in the menu.")] private Texture2D _picture;

        public string Scene => _scene;
        public string NameKey => $"arena.{_scene}.name";

        /// <summary>One line for the way there.</summary>
        public string StyleKey => $"arena.{_scene}.style";
        public Texture2D Picture => _picture;
    }
}
