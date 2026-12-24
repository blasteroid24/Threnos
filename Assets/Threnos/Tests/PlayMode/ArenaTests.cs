using System.Collections;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Threnos.Tests
{
    /// <summary>
    /// Plays in one arena, to catch broken references and surfaces the finisher forgets to darken. Every arena has to pass
    /// all of these.
    /// </summary>
    public abstract class ArenaTests
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private Keyboard _keyboard;
        private Renderer[] _arena;
        private bool _devTools;
        private KeptSettings _settings;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        /// <summary>The arena's place in the menu, which is what gets saved.</summary>
        protected abstract int Place { get; }

        /// <summary>The name of its scene, and of the object in it that holds everything.</summary>
        protected abstract string Name { get; }

        [UnitySetUp]
        public IEnumerator OpenTheArena()
        {
            _devTools = DevTools.AreOn;
            DevTools.AreOn = true;

            // Without a focused window, as in tools/test.sh, the Input System would ignore the keyboard.
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            _keyboard = InputSystem.AddDevice<Keyboard>();
            _settings = new KeptSettings(knowsControls: true);
            PlayerPrefs.SetInt(SavedSettings.ArenaKey, Place);
            yield return Arena.OpenFight(_keyboard);
            _arena = SceneManager.GetActiveScene().GetRootGameObjects().Single(root => root.name == Name)
                .GetComponentsInChildren<Renderer>();
            var room = Object.FindAnyObjectByType<TrainingRoom>();
            room.Match.OpponentRests = true;
            while (room.Match.Phase == MatchPhase.Intro) yield return null;
        }

        [TearDown]
        public void RestoreInput()
        {
            InputSystem.RemoveDevice(_keyboard);
            DevTools.AreOn = _devTools;
            _settings.PutBack();
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [UnityTest]
        public IEnumerator LastChord_DarkensEveryPartOfTheArena_AndBringsTheLightBack()
        {
            Assert.That(_arena, Is.Not.Empty);
            Assert.That(_arena.Select(Brightness), Is.All.GreaterThan(0.9f));

            Hold(Key.D);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Tap(Key.Digit1);
            yield return Tap(Key.I);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(_arena.Select(Brightness), Is.All.LessThan(0.2f));

            yield return new WaitForSecondsRealtime(4f);
            Assert.That(_arena.Select(Brightness), Is.All.GreaterThan(0.9f));
        }

        [UnityTest]
        public IEnumerator Light_StaysOnTheFightersFronts_WhenTheCameraTurns()
        {
            var camera = Object.FindAnyObjectByType<Camera>().transform;
            var light = Object.FindAnyObjectByType<Light>().transform;
            var startView = camera.forward;
            var startLight = camera.InverseTransformDirection(light.forward);

            for (var i = 0; i < 3; i++)
            {
                yield return Tap(Key.W);
                yield return new WaitForSecondsRealtime(0.75f);
            }

            Assert.That(Vector3.Angle(startView, camera.forward), Is.GreaterThan(45f));
            Assert.That(Vector3.Angle(startLight, camera.InverseTransformDirection(light.forward)), Is.LessThan(2f));
        }

        [Test]
        public void Hud_UsesItsLightTextOverTheDarkArena()
        {
            var name = Object.FindAnyObjectByType<TrainingHud>().Root.Q<Label>("fighter-name");
            Assert.That(name.resolvedStyle.color.grayscale, Is.GreaterThan(0.8f));
        }

        /// <summary>The readout belongs to the white training room. Here it would lie over the fight.</summary>
        [Test]
        public void NoPanelLiesOverTheFight_EvenWithTheDevTools()
        {
            var hud = Object.FindAnyObjectByType<TrainingHud>().Root;
            Assert.That(DevTools.AreOn, Is.True);
            Assert.That(hud.Query(className: "panel").ToList(), Is.Empty);
            Assert.That(hud.Q("frames-per-second"), Is.Null);
        }

        [Test]
        public void TheFight_HasItsLightAndItsShadows_FromThisArena()
        {
            var look = Object.FindAnyObjectByType<ArenaLook>();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(Name));
            Assert.That(look.gameObject.scene.name, Is.EqualTo(Name));
            Assert.That(look.Surfaces, Is.EquivalentTo(_arena), "The finisher darkens all of it");
            Assert.That(RenderSettings.customReflectionTexture, Is.Not.Null);
            Assert.That(Camera.main.backgroundColor, Is.EqualTo(look.Background));

            var shadows = Object.FindObjectsByType<Renderer>().Where(part => part.name == "Shadow").ToArray();
            Assert.That(shadows, Has.Length.EqualTo(2));
            Assert.That(shadows.Select(shadow => shadow.sharedMaterial), Is.All.SameAs(look.SoftShadow));
        }

        private static float Brightness(Renderer surface)
        {
            var properties = new MaterialPropertyBlock();
            surface.GetPropertyBlock(properties);
            return properties.GetColor(BaseColor).maxColorComponent;
        }

        private IEnumerator Tap(Key key)
        {
            Hold(key);
            yield return null;
            Hold();
            yield return null;
        }

        private void Hold(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
    }
}
