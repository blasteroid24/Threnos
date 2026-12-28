using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>The body for the other side, when both play the same fighter. It is told apart by its brightness too, not only by its color.</summary>
    public sealed class SecondColorsTests
    {
        private const string Models = "Assets/Threnos/Models/";
        private const string Prefabs = "Assets/Threnos/Prefabs/";
        private const int Size = 256;

        /// <summary>Of 255. Below this two shades look nearly alike in the arenas.</summary>
        private const int ClearlyLighterOrDarker = 40;

        private static readonly string[] Names = { "Vesper", "Tamsin", "Isolde", "Bako", "Oriel" };

        [Test]
        public void NothingOnTheBody_KeepsTheFirstColors([ValueSource(nameof(Names))] string name)
        {
            var first = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Models}{name}/{name}_Color.png");
            var second = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Models}{name}/{name}_Color2.png");
            var body = AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}{name}Second.prefab");
            var sheets = body.GetComponentsInChildren<Renderer>(true).SelectMany(part => part.sharedMaterials)
                .Where(material => material != null && material.HasProperty("_BaseMap")).Select(material => material.GetTexture("_BaseMap")).ToArray();
            Assert.That(sheets, Has.Member(second));
            Assert.That(sheets, Has.No.Member(first));
        }

        [Test]
        public void TheBodyIsTheSame_ButForItsColors([ValueSource(nameof(Names))] string name)
        {
            var first = AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}{name}.prefab");
            var second = AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}{name}Second.prefab");
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(second), Is.SameAs(first), "A change of the fighter has to reach both.");
            var changed = PrefabUtility.GetPropertyModifications(second)
                .Select(change => change.propertyPath)
                .Where(path => !path.StartsWith("m_LocalPosition") && !path.StartsWith("m_LocalRotation") && !path.StartsWith("m_LocalEulerAnglesHint"));
            Assert.That(changed, Is.All.Matches<string>(path => path == "m_Name" || path.StartsWith("m_Materials") || path == "_figurePrefab"));
        }

        [Test]
        public void AGoodPartOfTheBody_IsClearlyLighterOrDarker([ValueSource(nameof(Names))] string name)
        {
            var first = Shades($"{Models}{name}/{name}_Color.png");
            var second = Shades($"{Models}{name}/{name}_Color2.png");
            var used = 0;
            var different = 0;
            for (var i = 0; i < first.Length; i++)
            {
                if (first[i] < 8 && second[i] < 8) continue;
                used++;
                if (Mathf.Abs(first[i] - second[i]) >= ClearlyLighterOrDarker) different++;
            }

            Assert.That(different / (float)used, Is.GreaterThan(0.25f), "Skin, hair and leather stay.");
        }

        private static int[] Shades(string path)
        {
            var file = new Texture2D(2, 2);
            file.LoadImage(System.IO.File.ReadAllBytes(path));
            var pixels = file.GetPixels32();
            var step = file.width / Size;
            var shades = new int[Size * Size];
            for (var i = 0; i < shades.Length; i++)
            {
                var pixel = pixels[i / Size * step * file.width + i % Size * step];
                shades[i] = (pixel.r * 3 + pixel.g * 6 + pixel.b) / 10;
            }

            Object.DestroyImmediate(file);
            return shades;
        }
    }
}
