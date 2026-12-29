using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Threnos.Tests
{
    /// <summary>Checks what every arena's scene has to be: complete, small, and strictly apart from the others.</summary>
    public sealed class ArenaSceneTests
    {
        private const string Scenes = "Assets/Threnos/Scenes/";
        private const string Models = "Assets/Threnos/Models/";
        private const int MostTriangles = 60000;

        private static readonly string[] Arenas = { "BellFoundry", "Amphitheater", "NightMarket" };
        private static readonly string[] Shared = { "Loading", "Fight", "TrainingRoom" };
        private static readonly string[] Fighters = FighterSceneTests.Bodies.Select(body => "Fighters/" + body.Scene).ToArray();

        private Scene _scene;

        [TearDown]
        public void Close()
        {
            if (_scene.IsValid()) EditorSceneManager.CloseScene(_scene, removeScene: true);
        }

        /// <summary>One forgotten reference would keep an arena in the phone's memory during a fight in another one.</summary>
        [Test]
        public void NoOtherScene_NeedsAnythingOfAnArena(
            [ValueSource(nameof(Arenas))] string arena,
            [Values("Loading", "Fight", "TrainingRoom", "BellFoundry", "Amphitheater", "NightMarket")] string scene)
        {
            var needed = AssetDatabase.GetDependencies(Scenes + scene + ".unity", recursive: true)
                .Where(path => path.StartsWith(Models + arena + "/"));
            if (scene == arena) Assert.That(needed, Is.Not.Empty);
            else Assert.That(needed, Is.Empty);
        }

        [Test]
        public void TheFight_OffersEveryArena_AndTheBuildHasThem()
        {
            Open("Fight");
            var offered = Parts<ArenaStage>().Single().Arenas.Select(arena => arena.Scene).ToArray();
            Assert.That(offered, Is.EqualTo(Arenas));
            var built = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            Assert.That(built[0], Is.EqualTo(Scenes + "Loading.unity"), "The app starts there");
            Assert.That(built, Is.EquivalentTo(Shared.Concat(Arenas).Concat(Fighters).Select(name => Scenes + name + ".unity")));
        }

        [TestCaseSource(nameof(Arenas))]
        public void AnArena_IsOnlyThePlaceAndItsLook(string arena)
        {
            Open(arena);
            var look = Parts<ArenaLook>().Single();
            Assert.That(look.transform.parent, Is.Null);
            Assert.That(look.Surfaces, Is.EquivalentTo(Parts<Renderer>()), "The finisher darkens all of it");
            Assert.That(look.Surfaces.Select(part => part.sharedMaterial.HasColor("_BaseColor")), Is.All.True);
            Assert.That(look.SoftShadow, Is.Not.Null);

            // The fight has these, and two of them would get in each other's way.
            Assert.That(Parts<Camera>(), Is.Empty);
            Assert.That(Parts<Light>(), Is.Empty);
            Assert.That(Parts<AudioListener>(), Is.Empty);
            Assert.That(Parts<AudioSource>(), Is.Empty);
            Assert.That(Parts<Collider>(), Is.Empty);
        }

        [TestCaseSource(nameof(Arenas))]
        public void AnArena_SoundsLikeItself_AsLoudAsTheOthers(string arena)
        {
            Open(arena);
            var look = Parts<ArenaLook>().Single();
            var floor = arena switch { "BellFoundry" => "stone", "Amphitheater" => "mosaic", _ => "wood" };
            Assert.That(look.Ambience, Is.Not.Null);
            Assert.That(look.AmbienceVolume, Is.EqualTo(0.3f));
            Assert.That(look.Steps.Select(clip => clip.name), Is.EqualTo(new[] { 1, 2, 3 }.Select(i => $"step-{floor}-{i}")));
            Assert.That(look.Falls.Select(clip => clip.name), Is.EqualTo(new[] { 1, 2 }.Select(i => $"fall-{floor}-{i}")));
        }

        [TestCaseSource(nameof(Arenas))]
        public void AnArena_StaysWithinWhatAPhoneCanDraw(string arena)
        {
            Open(arena);
            var triangles = Parts<MeshFilter>().Sum(part => (int)part.sharedMesh.GetIndexCount(0) / 3);
            Assert.That(triangles, Is.LessThan(MostTriangles));
            foreach (var part in Parts<Renderer>())
            {
                Assert.That(part.sharedMaterials, Has.Length.EqualTo(1), part.name);
                Assert.That(part.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off), part.name);
            }
        }

        /// <summary>The camera of the opening scene is low and looks up, higher than the fight ever does.</summary>
        [TestCase("Amphitheater")]
        [TestCase("NightMarket")]
        public void TheSky_ReachesAboveEveryPictureOfTheOpening(string arena)
        {
            const float tallestFace = 1.85f;
            const float walkSpeed = 1.5f;
            Open(arena);
            var sky = Parts<Renderer>().Single(part => part.name.EndsWith("Sky")).bounds;
            var place = Vector3.right * Fight.DuelStartDistance * 0.5f * GroundSpace.MetersPerUnit;
            for (var left = OpeningScene.Ticks; left > 0; left--)
            {
                var meters = OpeningScene.MetersLeft(left, walkSpeed);
                var shot = OpeningScene.ShotAt(left, -place, place, meters, meters, tallestFace, tallestFace);
                var view = shot.Target - shot.Position;
                var level = new Vector2(view.x, view.z);
                var from = new Vector2(shot.Position.x, shot.Position.z);
                var rise = Mathf.Atan2(view.y, level.magnitude) + shot.FieldOfView * 0.5f * Mathf.Deg2Rad;
                var ahead = Vector2.Dot(from, level.normalized);
                var wayToSky = Mathf.Sqrt(ahead * ahead + sky.extents.x * sky.extents.x - from.sqrMagnitude) - ahead;
                Assert.That(sky.max.y, Is.GreaterThan(shot.Position.y + Mathf.Tan(rise) * wayToSky), $"{left} ticks before the end");
            }
        }

        private static IEnumerable<string> Pictures() =>
            AssetDatabase.FindAssets("t:Texture", Arenas.Select(arena => Models + arena).ToArray())
                .Select(AssetDatabase.GUIDToAssetPath).Where(path => path.EndsWith(".png")).Distinct();

        [TestCaseSource(nameof(Pictures))]
        public void APicture_IsPackedForPhones(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.mipmapEnabled, Is.True);
            Assert.That(importer.isReadable, Is.False, "It would be in the memory twice");
            foreach (var phone in new[] { "Android", "iPhone" })
            {
                var settings = importer.GetPlatformTextureSettings(phone);
                Assert.That(settings.overridden, Is.True, phone);
                Assert.That(settings.format.ToString(), Does.StartWith("ASTC"), phone);
            }
        }

        private void Open(string scene) =>
            _scene = EditorSceneManager.OpenScene(Scenes + scene + ".unity", OpenSceneMode.Additive);

        private T[] Parts<T>() where T : Component =>
            _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
    }
}
