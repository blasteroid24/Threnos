using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Things on a body that no clip moves, like cloth or plates that float beside it.</summary>
    internal abstract class LooseParts : MonoBehaviour
    {
        /// <summary>Call once per combat tick, when the body has its pose.</summary>
        public abstract void Tick();
    }
}
