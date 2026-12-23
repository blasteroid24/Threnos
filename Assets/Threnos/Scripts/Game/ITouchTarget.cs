using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Something fingers can touch. All places are in the panel's units.</summary>
    internal interface ITouchTarget
    {
        /// <summary>Whether there is a touch screen.</summary>
        bool IsShown { set; }

        /// <summary>Called once per rendered frame, before the fingers.</summary>
        void StartFrame();

        void Press(int finger, Vector2 at);
        void Move(int finger, Vector2 at);
        void Release(int finger);
        void ReleaseAll();
    }
}
