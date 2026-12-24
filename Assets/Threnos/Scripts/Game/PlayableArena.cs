using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A place the player can choose: its scene, and how the menu speaks of it.</summary>
    [Serializable]
    internal sealed class PlayableArena
    {
        [SerializeField, Tooltip("A scene of the build that holds nothing but the place and its ArenaLook.")]
        private string _scene;
        [SerializeField] private string _name;
        [SerializeField, Tooltip("One line for the menu.")] private string _style;

        public string Scene => _scene;
        public string Name => _name;
        public string Style => _style;
    }
}
