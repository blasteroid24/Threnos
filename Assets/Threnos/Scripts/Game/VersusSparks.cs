using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>
    /// Sparks that rise in front of a fighter's power on the versus screen, a few of them also in front of the fighter. Where each
    /// one is follows from the time alone, so nothing has to be kept.
    /// </summary>
    internal static class VersusSparks
    {
        private const int Count = 46;

        /// <summary>One in so many flies in front of the fighter. Those are larger, because they are close.</summary>
        private const int InFrontEvery = 5;
        private const float CloseSize = 1.6f;

        private const float ShortestLife = 2.4f;
        private const float LongestLife = 5.2f;

        /// <summary>As shares of the height of the screen.</summary>
        private const float SmallestSize = 0.002f;
        private const float LargestSize = 0.0052f;
        private const float Rise = 0.85f;
        private const float Sway = 0.03f;
        private const float SwaysPerLife = 1.5f;

        /// <summary>Longer than wide, so that they seem to fly.</summary>
        private const float Stretch = 2.4f;

        /// <summary>Their core is nearly white, whatever light they have.</summary>
        private const float CoreWhite = 0.7f;

        /// <summary>What differs from spark to spark. Each has a number of its own for it.</summary>
        private const int Place = 1;
        private const int Life = 2;
        private const int Start = 3;
        private const int Size = 4;

        private static readonly Vector2[] Around = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };

        public static void Draw(MeshGenerationContext context, VersusHalf half, Color light, float seconds, bool inFront)
        {
            var size = half.layout.size;
            var core = Color.Lerp(light, Color.white, CoreWhite);
            for (var i = 0; i < Count; i++)
            {
                if (i % InFrontEvery == 0 != inFront) continue;

                var life = Mathf.Lerp(ShortestLife, LongestLife, Share(i, Life));
                var age = Mathf.Repeat(seconds / life + Share(i, Start), 1f);
                var radius = Mathf.Lerp(SmallestSize, LargestSize, Share(i, Size)) * size.y * (inFront ? CloseSize : 1f);
                var sway = Mathf.Sin((age * SwaysPerLife + Share(i, Size)) * 2f * Mathf.PI) * Sway * size.y;
                var middle = new Vector2(
                    Share(i, Place) * size.x * 0.5f + (half.OnTheRight ? size.x * 0.5f : 0f) + sway,
                    size.y * (1f - Rise * age));
                if (half.Inside(middle) < radius) continue;

                DrawOne(context, middle, radius, light, core, Mathf.Sin(age * Mathf.PI));
            }
        }

        /// <summary>From 0 to 1, without any pattern, and always the same for the same spark.</summary>
        private static float Share(int index, int what) => Mathf.Repeat(Mathf.Sin(index * 12.9898f + what * 78.233f) * 43758.547f, 1f);

        private static void DrawOne(MeshGenerationContext context, Vector2 middle, float radius, Color light, Color core, float strength)
        {
            core.a = strength;
            light.a = 0f;
            var mesh = context.Allocate(Around.Length + 1, Around.Length * 3);
            mesh.SetNextVertex(new Vertex { position = new Vector3(middle.x, middle.y, Vertex.nearZ), tint = core });
            foreach (var way in Around)
                mesh.SetNextVertex(new Vertex
                {
                    position = new Vector3(middle.x + way.x * radius, middle.y + way.y * radius * Stretch, Vertex.nearZ),
                    tint = light,
                });
            for (var i = 0; i < Around.Length; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(1 + (i + 1) % Around.Length));
                mesh.SetNextIndex((ushort)(1 + i));
            }
        }
    }
}
