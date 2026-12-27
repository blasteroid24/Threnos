using UnityEngine;

namespace Threnos.Game
{
    /// <summary>What the strikes of one side look like, so that nobody's hits throw sparks that do not belong to them.</summary>
    internal readonly struct StrikeLook
    {
        /// <param name="color">Of the specials.</param>
        public StrikeLook(Color color, FighterView body)
        {
            Color = color;
            Burns = body.Burns;
            IsElectric = body.IsElectric;
            IsOfStone = body.IsOfStone;
            IsOfPaper = body.IsOfPaper;
        }

        private StrikeLook(Color color)
        {
            Color = color;
            Burns = IsElectric = IsOfStone = IsOfPaper = false;
        }

        public Color Color { get; }

        /// <summary>The finisher ends in fire, which the fighter brings along. Then it needs no other burst.</summary>
        public bool Burns { get; }

        /// <summary>Hits give off electricity, in <see cref="Color"/>.</summary>
        public bool IsElectric { get; }

        /// <summary>The specials are rock. The fighter brings the splinters along, so no sparks fly.</summary>
        public bool IsOfStone { get; }

        /// <summary>The specials are paper. The fighter brings the scraps along, so no sparks fly.</summary>
        public bool IsOfPaper { get; }

        /// <summary>Sparks, and nothing else.</summary>
        public static StrikeLook Plain(Color color) => new StrikeLook(color);
    }
}
