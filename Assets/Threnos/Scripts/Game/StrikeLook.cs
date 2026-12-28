using UnityEngine;

namespace Threnos.Game
{
    /// <summary>What the strikes of one side look like, so that nobody's hits throw sparks that do not belong to them.</summary>
    internal readonly struct StrikeLook
    {
        /// <param name="color">Of the specials.</param>
        public StrikeLook(Color color, StrikeStyle style)
        {
            Color = color;
            Style = style;
            IsElectric = style.Electricity != null;
        }

        public Color Color { get; }

        public StrikeStyle Style { get; }

        /// <summary>Hits give off electricity, in <see cref="Color"/>.</summary>
        public bool IsElectric { get; }

        /// <summary>Sparks, and nothing else.</summary>
        public static StrikeLook Plain(Color color) => new StrikeLook(color, new StrikeStyle());
    }
}
