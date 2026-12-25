using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A small thing folded out of paper, about one meter long along its forward axis. Every facet has corners of its own.</summary>
    internal sealed class PaperShape
    {
        private const int BallBands = 4;
        private const int BallSides = 6;

        private static readonly Color32 Paper = new Color32(222, 217, 205, 255);
        private static readonly Color32 Shade = new Color32(196, 192, 184, 255);
        private static readonly Color32 Coral = new Color32(214, 72, 74, 255);

        private readonly List<Vector3> _places = new List<Vector3>();
        private readonly List<Color32> _colors = new List<Color32>();

        private PaperShape()
        {
        }

        public Vector3[] Places { get; private set; }
        public Color32[] Colors { get; private set; }

        /// <summary>A long sharp sheet with a fold along its middle, coral below: what she throws.</summary>
        public static PaperShape Blade()
        {
            var shape = new PaperShape();
            var tip = new Vector3(0f, 0f, 0.5f);
            var end = new Vector3(0f, 0.02f, -0.36f);
            var ridge = new Vector3(0f, 0.07f, -0.12f);
            foreach (var side in new[] { -1f, 1f })
            {
                var wing = new Vector3(0.17f * side, -0.02f, -0.2f);
                var barb = new Vector3(0.09f * side, 0.01f, -0.5f);
                shape.Add(tip, wing, ridge, side < 0f ? Paper : Shade);
                shape.Add(ridge, wing, end, side < 0f ? Shade : Paper);
                shape.Add(end, wing, barb, Coral);
                shape.Add(tip - Below, wing - Below, end - Below, Coral);
            }

            return shape.Finished();
        }

        /// <summary>A torn corner with one fold.</summary>
        public static PaperShape Scrap(bool isCoral)
        {
            var shape = new PaperShape();
            Vector3 front = new Vector3(0.05f, 0f, 0.5f), back = new Vector3(-0.08f, 0f, -0.45f);
            shape.Add(front, new Vector3(-0.36f, 0.12f, 0.06f), back, isCoral ? Coral : Paper);
            shape.Add(front, new Vector3(0.3f, 0.14f, -0.1f), back, isCoral ? Coral : Shade);
            return shape.Finished();
        }

        /// <summary>A crumpled sheet.</summary>
        public static PaperShape Ball()
        {
            var shape = new PaperShape();
            var dice = new Dice(5381);
            var corners = new Vector3[BallBands + 1, BallSides];
            for (var band = 0; band <= BallBands; band++)
            {
                var up = Mathf.PI * band / BallBands;
                for (var side = 0; side < BallSides; side++)
                {
                    var around = 2f * Mathf.PI * (side + 0.5f * (band % 2)) / BallSides;
                    var isPole = band is 0 or BallBands;
                    var reach = isPole ? 0.44f : dice.Between(0.33f, 0.52f);
                    corners[band, side] = reach * new Vector3(
                        Mathf.Sin(up) * Mathf.Cos(around), Mathf.Cos(up), Mathf.Sin(up) * Mathf.Sin(around));
                }
            }

            for (var band = 0; band < BallBands; band++)
            {
                for (var side = 0; side < BallSides; side++)
                {
                    var next = (side + 1) % BallSides;
                    var color = dice.Roll() < 0.12f ? Coral : dice.Roll() < 0.5f ? Paper : Shade;
                    if (band > 0) shape.Add(corners[band, side], corners[band, next], corners[band + 1, side], color);
                    if (band < BallBands - 1)
                        shape.Add(corners[band, next], corners[band + 1, next], corners[band + 1, side], color);
                }
            }

            return shape.Finished();
        }

        /// <summary>The coral side lies so far under the paper side.</summary>
        private static Vector3 Below => new Vector3(0f, 0.012f, 0f);

        private void Add(Vector3 a, Vector3 b, Vector3 c, Color32 color)
        {
            _places.Add(a);
            _places.Add(b);
            _places.Add(c);
            for (var i = 0; i < 3; i++) _colors.Add(color);
        }

        private PaperShape Finished()
        {
            Places = _places.ToArray();
            Colors = _colors.ToArray();
            return this;
        }
    }
}
