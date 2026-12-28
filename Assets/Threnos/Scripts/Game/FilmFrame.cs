using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Where a strip lies in the layout. It is the button that <see cref="ScreenButtons"/> finds under the finger.</summary>
    [UxmlElement]
    internal sealed partial class FilmFrame : VisualElement
    {
        /// <summary>Set by the strip itself.</summary>
        public ISwipeable Strip { get; set; }
    }
}
