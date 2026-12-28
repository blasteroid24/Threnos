using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Alone in a scene of its own. Whoever loads that scene has this one body in the memory, and nobody else's.</summary>
    internal sealed class StoredFighter : MonoBehaviour
    {
        [SerializeField] private FighterView _body;

        public FighterView Body => _body;
    }
}
