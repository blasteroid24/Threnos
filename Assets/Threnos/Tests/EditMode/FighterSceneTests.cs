using System.Linq;
using NUnit.Framework;
using Threnos.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Threnos.Tests
{
    /// <summary>
    /// Every body lies in a scene of its own. If one of them were wired into the fight, or into another one's scene, it would be in the
    /// memory of the phone all the time, and nobody would notice.
    /// </summary>
    public sealed class FighterSceneTests
    {
        private const string Folder = "Assets/Threnos/Scenes/";
        private const string Prefabs = "Assets/Threnos/Prefabs/";

        internal static readonly (string Scene, string Prefab)[] Bodies =
        {
            ("Marrow", "Marrow"), ("Echo", "Opponent"), ("Vesper", "Vesper"), ("Tamsin", "Tamsin"), ("Isolde", "Isolde"),
            ("Bako", "Bako"), ("Oriel", "Oriel"), ("VesperSecond", "VesperSecond"), ("TamsinSecond", "TamsinSecond"),
            ("IsoldeSecond", "IsoldeSecond"), ("BakoSecond", "BakoSecond"), ("OrielSecond", "OrielSecond"),
        };

        private const string Second = "Second";

        private Scene _scene;

        [TearDown]
        public void Close()
        {
            if (_scene.IsValid()) EditorSceneManager.CloseScene(_scene, removeScene: true);
        }

        [Test]
        public void AFightersScene_HoldsNothingButTheBody([ValueSource(nameof(Bodies))] (string Scene, string Prefab) body)
        {
            _scene = EditorSceneManager.OpenScene(Folder + "Fighters/" + body.Scene + ".unity", OpenSceneMode.Additive);
            var root = _scene.GetRootGameObjects().Single();
            Assert.That(root.transform.childCount, Is.Zero);
            Assert.That(root.name, Is.EqualTo("Stored fighter"), "With the name of the body it would be taken for it.");
            Assert.That(root.GetComponents<Component>(), Has.Length.EqualTo(2), "Its place and the body");
            Assert.That(AssetDatabase.GetAssetPath(root.GetComponent<StoredFighter>().Body), Is.EqualTo(PathOf(body.Prefab)));
            // The second colors are made from the first body. Of that a build takes only what is shown.
            var needed = body.Scene == "Echo" ? new[] { body.Prefab, "Marrow" }
                : body.Scene.EndsWith(Second) ? new[] { body.Prefab, body.Prefab.Replace(Second, string.Empty) }
                : new[] { body.Prefab };
            Assert.That(BodiesNeededBy("Fighters/" + body.Scene), Is.EquivalentTo(needed.Select(PathOf)));
        }

        [Test]
        public void NothingElse_KeepsABodyInTheMemory([Values("Loading", "Fight", "BellFoundry", "Amphitheater", "NightMarket")] string scene)
        {
            Assert.That(BodiesNeededBy(scene), Is.Empty);
            Assert.That(
                AssetDatabase.GetDependencies(Folder + scene + ".unity", recursive: true)
                    .Where(path => Bodies.Any(body => path.StartsWith("Assets/Threnos/Models/" + body.Prefab + "/"))),
                Is.Empty);
        }

        private static string[] BodiesNeededBy(string scene)
        {
            var bodies = Bodies.Select(body => PathOf(body.Prefab)).ToArray();
            return AssetDatabase.GetDependencies(Folder + scene + ".unity", recursive: true).Where(bodies.Contains).ToArray();
        }

        private static string PathOf(string prefab) => Prefabs + prefab + ".prefab";
    }
}
