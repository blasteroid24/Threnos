using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Threnos.Tests
{
    /// <summary>Changes the arena in the menu and fights there.</summary>
    public sealed class ArenaChoiceTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string Foundry = "BellFoundry";
        private const string Amphitheater = "Amphitheater";
        private const string NightMarket = "NightMarket";

        /// <summary>In the order of the menu.</summary>
        private static readonly string[] Places = { Foundry, Amphitheater, NightMarket };

        /// <summary>Longer than the dark takes to come.</summary>
        private const float Dark = 0.3f;

        private Keyboard _keyboard;
        private GameScreens _screens;
        private TrainingRoom _room;
        private VisualElement _panel;
        private KeptSettings _settings;
        private bool _devTools;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [SetUp]
        public void PlugIn()
        {
            _devTools = DevTools.AreOn;
            DevTools.AreOn = false;
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _settings = new KeptSettings(knowsControls: true);
        }

        [TearDown]
        public void UnPlug()
        {
            _settings.PutBack();
            DevTools.AreOn = _devTools;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [UnityTest]
        public IEnumerator ThePictures_SwapThePlaceAndItsWords_AndTheChoiceIsKept()
        {
            yield return OpenMenu();
            ExpectAt(0);
            yield return Choose(1);
            ExpectAt(1);
            yield return Choose(2);
            ExpectAt(2);
            yield return Choose(0);
            ExpectAt(0);
            yield return Choose(2);

            // As after closing and opening the app.
            yield return OpenMenu();
            ExpectAt(2);
            yield return Choose(1);
            ExpectAt(1);

            // The place that is here already does not go away and come back.
            Press("arena-1");
            Assert.That(_screens.IsChanging, Is.False);
        }

        [UnityTest]
        public IEnumerator TheOldArena_LeavesTheMemory_BeforeTheNewOneComesIn()
        {
            yield return OpenMenu();
            ExpectOnlyThePicturesOf(Foundry);

            // All the way round, so that every arena comes and goes once.
            foreach (var next in new[] { Amphitheater, NightMarket, Foundry })
            {
                Press("arena-" + Array.IndexOf(Places, next));
                var sawNone = false;
                while (_screens.IsChanging)
                {
                    Assert.That(ArenasHere(), Is.LessThanOrEqualTo(1));
                    if (ArenasHere() == 0) sawNone |= Places.All(place => PicturesOf(place) == 0);
                    yield return null;
                }

                Assert.That(sawNone, Is.True, next);
                ExpectOnlyThePicturesOf(next);
            }
        }

        [UnityTest]
        public IEnumerator TheChange_HappensInTheDark_WithNothingToPress_WhileTheMusicPlaysOn()
        {
            yield return OpenMenu();
            var music = Object.FindAnyObjectByType<ScreenMusic>().GetComponent<AudioSource>();
            yield return new WaitForSecondsRealtime(0.5f);
            Press("arena-1");
            Assert.That(_panel.Q<Label>("travel-name").text, Is.EqualTo("AMPHITHEATER"), "Never the old one on the way in");
            var stage = Object.FindAnyObjectByType<ArenaStage>();
            while (!stage.IsChanging) yield return null;

            while (_screens.IsChanging)
            {
                Assert.That(_panel.Q("cover").resolvedStyle.opacity, Is.EqualTo(1f));
                Assert.That(_panel.Q("travel").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(_panel.Q<Label>("travel-name").text, Is.EqualTo("AMPHITHEATER"));
                Assert.That(music.isPlaying, Is.True);
                yield return Arena.Press(_keyboard, Key.Enter);
                Assert.That(_screens.Flow.Current, Is.EqualTo(GameScreen.Menu));
            }

            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(_panel.Q("cover").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        }

        /// <summary>What an arena brings must not stay behind in the next one.</summary>
        [UnityTest]
        public IEnumerator TheFoundry_LooksTheSame_AfterAVisitToTheOthers()
        {
            yield return OpenMenu();
            var before = Light();
            yield return Choose(1);
            var dawn = Light();
            Assert.That(dawn, Is.Not.EqualTo(before));
            yield return Choose(2);
            Assert.That(Light(), Is.Not.EqualTo(before));
            Assert.That(Light(), Is.Not.EqualTo(dawn));
            yield return Choose(0);
            Assert.That(Light(), Is.EqualTo(before));
        }

        [UnityTest]
        public IEnumerator BothFighters_FightThere_InMatchAndPractice(
            [Values(1, 2)] int place, [Values("match", "practice")] string mode, [Values(0, 1)] int fighter)
        {
            PlayerPrefs.SetString(SavedSettings.ArenaKey, Places[place]);
            PlayerPrefs.SetString(SavedSettings.FighterKey, fighter == 0 ? "marrow-quill" : "vesper-lune");
            yield return OpenMenu();
            Press(mode);
            yield return Arena.Until(GameScreen.Fight);
            while (_room.Match.Phase == MatchPhase.Intro) yield return null;
            Assert.That(_room.Chosen, Is.EqualTo(fighter));
            Assert.That(_room.Match.IsPractice, Is.EqualTo(mode == "practice"));
            yield return new WaitForSecondsRealtime(1f);
            ExpectAt(place);
        }

        [UnityTest]
        public IEnumerator ARematch_ARestart_AndTheWayBackToTheMenu_KeepTheArena([Values(1, 2)] int place)
        {
            yield return OpenMenu();
            yield return Choose(place);
            Press("match");
            yield return Arena.Until(GameScreen.Fight);
            _room.Match.OpponentRests = true;
            var look = Object.FindAnyObjectByType<ArenaLook>();
            Press("pause-button");
            Press("restart");
            yield return Arena.Until(GameScreen.Fight);
            for (var round = 0; round < Match.RoundsToWin; round++)
            {
                while (_room.Match.Phase != MatchPhase.Fighting) yield return null;
                _room.Fight.HurtFighter(1000);
                while (_room.Match.Phase == MatchPhase.Fighting) yield return null;
            }

            yield return Arena.Until(GameScreen.Result);
            Press("rematch");
            Assert.That(_panel.Q("travel").style.display.value, Is.EqualTo(DisplayStyle.None), "It goes nowhere");
            yield return Arena.Until(GameScreen.Fight);
            Press("pause-button");
            Press("quit");
            yield return Arena.Until(GameScreen.Menu);
            Assert.That(Object.FindAnyObjectByType<ArenaLook>(), Is.SameAs(look), "It was never loaded again");
            ExpectAt(place);
        }

        /// <summary>An older version of the game may have fewer arenas than the one that saved the choice.</summary>
        [UnityTest]
        public IEnumerator AnArenaThatDoesNotExist_BecomesTheFirst()
        {
            PlayerPrefs.SetString(SavedSettings.ArenaKey, "Lighthouse");
            PlayerPrefs.SetString(SavedSettings.FighterKey, "somebody-new");
            yield return OpenMenu();
            ExpectAt(0);
            Assert.That(_room.Chosen, Is.Zero);
            Assert.That(PlayerPrefs.GetString(SavedSettings.ArenaKey), Is.EqualTo("Lighthouse"), "The newer version still finds it.");
            Assert.That(PlayerPrefs.GetString(SavedSettings.FighterKey), Is.EqualTo("somebody-new"));
        }

        [UnityTest]
        public IEnumerator WhatWasSavedAsAPlaceInTheList_IsStillChosen()
        {
            PlayerPrefs.SetInt(SavedSettings.OldArenaKey, 1);
            PlayerPrefs.SetInt(SavedSettings.OldFighterKey, 3);
            yield return OpenMenu();
            ExpectAt(1);
            Assert.That(_room.Fighters[_room.Chosen].File.name, Is.EqualTo("isolde-kray"));
        }

        [UnityTest]
        public IEnumerator AChoice_IsSavedByItsName()
        {
            yield return OpenMenu();
            yield return Choose(2);
            Assert.That(PlayerPrefs.GetString(SavedSettings.ArenaKey), Is.EqualTo("NightMarket"));
        }

        [UnityTest]
        public IEnumerator AnArenasSound_IsHeardOnlyThere_AndWaitsWithThePausedFight(
            [Values(0, 1, 2)] int place)
        {
            var sounds = new[] { "foundry-fire", "amphitheater-sea", "night-market-train" };
            yield return OpenMenu();
            var sound = Object.FindAnyObjectByType<ArenaSound>();
            var source = sound.GetComponent<AudioSource>();
            Assert.That((source.isPlaying, source.clip.name), Is.EqualTo((true, sounds[0])));

            yield return Choose(place);
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.That((sound.IsHeard, source.isPlaying), Is.EqualTo((true, true)));
            Assert.That(source.clip.name, Is.EqualTo(sounds[place]));
            Assert.That(source.loop, Is.True);
            Assert.That(source.volume, Is.InRange(0.05f, 0.4f), "Quiet, under everything else");

            Press("match");
            yield return Arena.Until(GameScreen.Fight);
            Press("pause-button");
            yield return null;
            yield return null;
            var heard = source.timeSamples;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(source.ignoreListenerPause, Is.False);
            Assert.That(source.timeSamples, Is.EqualTo(heard));

            Press("quit");
            yield return Arena.Until(GameScreen.Menu);
            Assert.That(source.isPlaying, Is.True);
            var next = (place + 1) % sounds.Length;
            yield return Choose(next);
            Assert.That((source.isPlaying, source.clip.name), Is.EqualTo((true, sounds[next])));
        }

        [UnityTest]
        public IEnumerator TheArena_AllocatesNoMemory_DuringAFight([Values(1, 2)] int place)
        {
            PlayerPrefs.SetString(SavedSettings.ArenaKey, Places[place]);
            yield return OpenMenu();
            Press("match");
            yield return Arena.Until(GameScreen.Fight);
            _room.Match.OpponentRests = true;
            yield return new WaitForSecondsRealtime(2f);
            var updates = new MonoBehaviour[] { _screens, _room, Object.FindAnyObjectByType<ArenaSound>() }
                .Select(part => (Action)Delegate.CreateDelegate(typeof(Action), part, part.GetType().GetMethod("Update", Hidden)))
                .ToArray();
            foreach (var update in updates) update();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 100; i++)
                foreach (var update in updates)
                    update();
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        private IEnumerator OpenMenu()
        {
            yield return Arena.OpenMenu(_keyboard);
            _screens = Object.FindAnyObjectByType<GameScreens>();
            _room = Object.FindAnyObjectByType<TrainingRoom>();
            _panel = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.panel.visualTree;
        }

        private IEnumerator Choose(int place)
        {
            Press("arena-" + place);
            yield return new WaitForSecondsRealtime(Dark);
            yield return Arena.Until(GameScreen.Menu);
        }

        private void Press(string button) =>
            typeof(GameScreens).GetMethod("Press", Hidden).Invoke(_screens, new object[] { button });

        private void ExpectAt(int place)
        {
            var (name, style) = place switch
            {
                0 => ("BELL FOUNDRY", "Flooded, by furnace light"),
                1 => ("AMPHITHEATER", "Drowned, at misty dawn"),
                _ => ("NIGHT MARKET", "A train that never stops"),
            };
            ExpectOnly(Places[place], name, style);
        }

        private static void ExpectOnlyThePicturesOf(string arena)
        {
            foreach (var place in Places)
                Assert.That(PicturesOf(place), place == arena ? Is.Not.Zero : Is.Zero, $"{place}, in {arena}");
        }

        private void ExpectOnly(string scene, string name, string style)
        {
            Assert.That(ArenasHere(), Is.EqualTo(1));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(scene));
            Assert.That(_panel.Q<Label>("menu-arena-name").text, Is.EqualTo(name));
            Assert.That(_panel.Q<Label>("travel-style").text, Is.EqualTo(style));
        }

        private static int ArenasHere() =>
            Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .Count(scene => Places.Contains(scene.name) && scene.isLoaded);

        /// <summary>How many of an arena's own big pictures are in the memory. No name is used by two.</summary>
        private static int PicturesOf(string arena)
        {
            var names = arena switch
            {
                Foundry => new[] { "BuildA", "BuildB", "BuildC" },
                Amphitheater => new[] { "StoneA", "StoneB", "Statues" },
                _ => new[] { "Deck", "Market", "Train" },
            };
            return Resources.FindObjectsOfTypeAll<Texture2D>().Count(picture => names.Contains(picture.name));
        }

        private static string Light()
        {
            var lights = Object.FindObjectsByType<Light>().OrderBy(light => light.name)
                .Select(light => $"{light.name} {light.color} {light.intensity} {light.shadowStrength}");
            var shadow = Object.FindObjectsByType<Renderer>().First(part => part.name == "Shadow").sharedMaterial.name;
            var around = new SphericalHarmonicsL2[1];
            LightProbes.GetInterpolatedProbe(Vector3.up, null, out around[0]);
            return string.Join("\n", lights) + $"\n{shadow} {Camera.main.backgroundColor} {RenderSettings.ambientMode} " +
                $"{RenderSettings.ambientSkyColor} {RenderSettings.ambientEquatorColor} {RenderSettings.ambientGroundColor} " +
                $"{RenderSettings.customReflectionTexture.width} {RenderSettings.sun.name} {around[0].GetHashCode()}";
        }
    }
}
