using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>A button that can also be pushed along with a finger. Places are in the panel's units.</summary>
    internal interface ISwipeable
    {
        void Grab(Vector2 at);

        /// <summary>The finger may have left the strip by now, and still holds it.</summary>
        void Drag(Vector2 at);

        /// <returns>What was tapped, or null when the strip was pushed.</returns>
        VisualElement LetGo();
    }
}
