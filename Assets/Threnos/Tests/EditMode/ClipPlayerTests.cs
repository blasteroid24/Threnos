using System;
using System.Linq;
using NUnit.Framework;
using Threnos.Game;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Threnos.Tests
{
    /// <summary>
    /// The Editor can sample clips directly, so here that is the measure for what phones have to show.
    /// </summary>
    public sealed class ClipPlayerTests
    {
        private const string Folder = "Assets/Threnos/Models/Marrow";
        private const string Model = Folder + "/Marrow.fbx";
        private const int MostFrames = 200;

        private GameObject _expected;
        private GameObject _shown;

        [SetUp]
        public void MakeTwoBodies()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            _expected = Object.Instantiate(model);
            _shown = Object.Instantiate(model);
        }

        [TearDown]
        public void RemoveThem()
        {
            Object.DestroyImmediate(_expected);
            Object.DestroyImmediate(_shown);
        }

        [Test]
        public void OnTheFramesOfAClip_TheBodyIsExact()
        {
            var (degrees, meters) = MostDifference(0f);

            Assert.That(degrees, Is.LessThan(0.1f));
            Assert.That(meters, Is.LessThan(0.0005f));
        }

        /// <summary>
        /// The two ways to play a clip smooth the way from one frame to the next a little differently.
        /// </summary>
        [Test]
        public void BetweenTheFramesOfAClip_TheBodyStaysClose() =>
            Assert.That(MostDifference(0.5f).Meters, Is.LessThan(0.025f));

        [Test]
        public void AnUnpreparedClip_IsRefused()
        {
            var clips = Clips();
            using var player = new ClipPlayer(RigOf(_shown).AddComponent<Animator>(), clips.Skip(1));

            Assert.That(() => player.Show(clips[0], 0f), Throws.TypeOf<ArgumentException>());
        }

        /// <summary>What a body learned from one opponent must not stay in the memory when the next one comes.</summary>
        [Test]
        public void ClipsThatWereAdded_CanBeTakenAwayAgain_AndTheOthersStillPlay()
        {
            var clips = Clips();
            var rig = RigOf(_shown);
            using var player = new ClipPlayer(rig.AddComponent<Animator>(), clips.Take(2));
            var hand = rig.GetComponentsInChildren<Transform>().Single(bone => bone.name == "Hand.R");
            var time = clips[1].length * 0.5f;
            player.Show(clips[1], time);
            var expected = hand.position;

            // One of them was there from the start, and stays.
            for (var opponent = 2; opponent < 5; opponent++)
            {
                player.Add(clips[opponent]);
                player.Add(clips[0]);
                player.Show(clips[opponent], 0f);
                player.RemoveAdded();
                var added = clips[opponent];
                Assert.That(() => player.Show(added, 0f), Throws.TypeOf<ArgumentException>());
                player.Show(clips[0], 0f);
                player.Show(clips[1], time);
                Assert.That(Vector3.Distance(hand.position, expected), Is.LessThan(0.0001f));
            }
        }

        /// <param name="between">0 looks at the clips' own frames, 0.5 halfway to the next ones.</param>
        private (float Degrees, float Meters) MostDifference(float between)
        {
            var clips = Clips();
            Assert.That(clips, Has.Length.GreaterThan(10));
            var expectedRig = RigOf(_expected);
            var shownRig = RigOf(_shown);
            using var player = new ClipPlayer(shownRig.AddComponent<Animator>(), clips);
            var expected = expectedRig.GetComponentsInChildren<Transform>();
            var shown = shownRig.GetComponentsInChildren<Transform>();
            var degrees = 0f;
            var meters = 0f;

            // Backward and from clip to clip, as in a fight.
            for (var frame = MostFrames; frame >= 0; frame--)
            {
                foreach (var clip in clips)
                {
                    var time = (frame + between) / clip.frameRate;
                    if (time > clip.length) continue;

                    clip.SampleAnimation(expectedRig, time);
                    player.Show(clip, time);
                    for (var i = 0; i < expected.Length; i++)
                    {
                        degrees = Mathf.Max(
                            degrees, Quaternion.Angle(shown[i].localRotation, expected[i].localRotation));
                        meters = Mathf.Max(meters, Vector3.Distance(shown[i].position, expected[i].position));
                    }
                }
            }

            return (degrees, meters);
        }

        private static AnimationClip[] Clips() =>
            AssetDatabase.FindAssets("t:AnimationClip", new[] { Folder + "/Moves", Folder + "/Footwork" })
                .Distinct()
                .SelectMany(id => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(id)))
                .OfType<AnimationClip>()
                .Where(clip => !clip.name.StartsWith("__preview"))
                .ToArray();

        private static GameObject RigOf(GameObject body) =>
            body.GetComponentsInChildren<Transform>().Single(bone => bone.name == "Hips").parent.gameObject;
    }
}
