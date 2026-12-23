using System.Collections;
using NUnit.Framework;
using Threnos.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace Threnos.Tests
{
    /// <summary>Opens the arena and goes through its screens, the way a player does.</summary>
    internal static class Arena
    {
        private const float LongestWait = 10f;

        /// <summary>Ends on the first tick of the first round. The player must know the controls page already.</summary>
        public static IEnumerator OpenFight(Keyboard keyboard)
        {
            yield return OpenMenu(keyboard);
            yield return Press(keyboard, Key.Enter);
            yield return Until(GameScreen.Fight);
        }

        public static IEnumerator OpenMenu(Keyboard keyboard)
        {
            yield return SceneManager.LoadSceneAsync("BellFoundry");
            yield return Until(GameScreen.Title);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Press(keyboard, Key.Enter);
            yield return Until(GameScreen.Menu);

            // The name glides up first, then the buttons come in.
            yield return new WaitForSecondsRealtime(1f);
        }

        /// <summary>Waits for a screen, and for the change to it to be over.</summary>
        public static IEnumerator Until(GameScreen screen)
        {
            var screens = Object.FindAnyObjectByType<GameScreens>();
            var end = Time.realtimeSinceStartup + LongestWait;
            while (screens.Flow.Current != screen || screens.IsChanging)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), $"{screen} never came, it is {screens.Flow.Current}.");
                yield return null;
            }
        }

        public static IEnumerator Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }
    }
}
