using System.Collections;
using System.Linq;
using NUnit.Framework;
using Threnos.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Threnos.Tests
{
    /// <summary>Whether only those fighters are in the memory who are needed, whatever the player does and however fast.</summary>
    public sealed class FighterStageTests
    {
        private const float LongestWait = 10f;

        private static readonly string[] Scenes = { "Marrow", "Echo", "Vesper", "Tamsin", "Isolde", "Bako", "Oriel", "TamsinSecond" };

        private Keyboard _keyboard;
        private KeptSettings _settings;
        private TrainingRoom _room;
        private FighterStage _stage;
        private ArenaStage _arena;
        private int _most;

        [UnitySetUp]
        public IEnumerator OpenTheMenu()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _settings = new KeptSettings(knowsControls: true);
            yield return Arena.OpenMenu(_keyboard);
            _room = Object.FindAnyObjectByType<TrainingRoom>();
            _stage = Object.FindAnyObjectByType<FighterStage>();
            _arena = Object.FindAnyObjectByType<ArenaStage>();
            _most = 0;
        }

        [TearDown]
        public void PutBack()
        {
            _settings.PutBack();
            InputSystem.RemoveDevice(_keyboard);
        }

        [UnityTest]
        public IEnumerator BehindTheMenu_ThereIsOne_AndInAFightThereAreTwo()
        {
            yield return Settled();
            Expect(new[] { "Marrow" }, "Marrow");
            _room.CallOpponent(0);
            yield return Settled();
            Expect(new[] { "Marrow", "Echo" }, "Marrow", "Opponent");
            Assert.That(_room.OpponentView, Is.Null, "Nobody let them in yet.");
            _room.LetOpponentIn();
            Assert.That(_room.OpponentView, Is.SameAs(_stage.Other));

            _room.StandBy();
            Assert.That(_room.OpponentView, Is.Null);
            yield return Settled();
            Expect(new[] { "Marrow" }, "Marrow");
        }

        [UnityTest]
        public IEnumerator WhileTheNextOneIsOnTheWay_TheLastOneStays()
        {
            yield return Settled();
            var marrow = _room.FighterView;
            _room.Choose(1);
            Assert.That((_room.Chosen, _room.IsWaiting), Is.EqualTo((1, true)));
            while (_room.IsWaiting)
            {
                Assert.That(_room.FighterView, Is.SameAs(marrow));
                Assert.That(marrow == null, Is.False, "The place behind the menu is never empty.");
                yield return null;
            }

            Assert.That(_room.FighterView.name, Is.EqualTo("Vesper"));
            yield return Settled();
            Expect(new[] { "Vesper" }, "Vesper");
        }

        /// <summary>A body that still knew its last opponent would keep all of their movements in the memory.</summary>
        [UnityTest]
        public IEnumerator AfterAFight_NothingOfTheOpponentStaysInTheMemory()
        {
            _room.Choose(4);
            yield return Settled();
            var before = Clips();
            Assert.That(before, Is.Not.Empty);
            _room.CallBoth(4, 1);
            yield return Settled();
            _room.LetOpponentIn();
            Assert.That(Clips().Except(before).Count(), Is.GreaterThan(30));
            _room.StandBy();
            yield return Settled();
            Assert.That(Clips().Except(before), Is.Empty);
        }

        /// <summary>Somebody runs through all pictures and starts to fight at once.</summary>
        [UnityTest]
        public IEnumerator HoweverFastThePlayerChooses_TheLastChoiceCounts_AndThereAreNeverMoreThanTwo([Values(0, 1, 7)] int framesBetween)
        {
            foreach (var fighter in new[] { 1, 2, 3, 4, 5, 0, 4, 3 })
            {
                _room.Choose(fighter);
                for (var i = 0; i < framesBetween; i++) yield return Count();
            }

            _room.CallOpponent(0);
            yield return Settled();
            Expect(new[] { "Isolde", "Marrow" }, "Isolde", "Marrow");
            Assert.That(_most, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator SomebodyWhoMeetsThemselves_MeetsThemInOtherColors()
        {
            _room.Choose(2);
            _room.CallBoth(2, 2);
            yield return Settled();
            Expect(new[] { "Tamsin", "TamsinSecond" }, "Tamsin", "TamsinSecond");
            Assert.That(_stage.Other.name, Is.EqualTo("TamsinSecond"));
        }

        /// <summary>From the result page, where two are there and the next one is a third.</summary>
        [UnityTest]
        public IEnumerator AnotherFighterAfterAFight_GetsThePlaceOfTheLastOne()
        {
            _room.CallOpponent(0);
            yield return Settled();
            _room.StandBy();
            _room.Choose(4);
            _room.CallOpponent(0);
            yield return Settled();
            Expect(new[] { "Marrow", "Bako" }, "Bako", "Marrow");
            Assert.That(_most, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator WhoeverArrives_HasTheShadowOfTheArena_AndStandsInTheSceneOfTheFight()
        {
            _arena.Open(1);
            _room.Choose(5);
            _room.CallBoth(5, 3);
            yield return Settled();
            while (_arena.IsChanging) yield return null;
            var shadow = Object.FindAnyObjectByType<ArenaLook>().SoftShadow;
            Assert.That(_stage.Own.SoftShadow.sharedMaterial, Is.SameAs(shadow));
            Assert.That(_stage.Other.SoftShadow.sharedMaterial, Is.SameAs(shadow));
            Assert.That(new[] { _stage.Own, _stage.Other }.Select(body => body.gameObject.scene), Is.All.EqualTo(_room.gameObject.scene));
        }

        private IEnumerator Settled()
        {
            var end = Time.realtimeSinceStartup + LongestWait;
            do
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "They never came.");
                yield return Count();
            }
            while (_stage.IsBusy);

            // Whoever was sent away is gone at the end of the frame.
            yield return null;
        }

        private static string[] Clips() =>
            Resources.FindObjectsOfTypeAll<AnimationClip>().Select(clip => clip.name + clip.length).Distinct().ToArray();

        private object Count()
        {
            _most = Mathf.Max(_most, Loaded().Length);
            return null;
        }

        private static void Expect(string[] scenes, params string[] bodies)
        {
            Assert.That(Loaded(), Is.EquivalentTo(scenes));
            Assert.That(Object.FindObjectsByType<FighterView>().Select(view => view.name), Is.EquivalentTo(bodies));
        }

        private static string[] Loaded() =>
            Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Select(scene => scene.name)
                .Where(Scenes.Contains).ToArray();
    }
}
