using System.Collections;
using NUnit.Framework;
using Threnos.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace Threnos.Tests
{
    /// <summary>Opens the fight and goes through its screens, the way a player does.</summary>
    internal static class Arena
    {
        private const float LongestWait = 10f;

        /// <summary>Ends on the first tick of the first round. The player must know the controls page already.</summary>
        /// <param name="opponent">Whom the computer plays, always. In the game it is somebody else every time.</param>
        public static IEnumerator OpenFight(Keyboard keyboard, int opponent = 0)
        {
            yield return OpenMenu(keyboard, opponent);
            yield return Press(keyboard, Key.Enter);
            yield return Until(GameScreen.Fight);
        }

        public static IEnumerator OpenMenu(Keyboard keyboard, int opponent = 0)
        {
            yield return SceneManager.LoadSceneAsync("Fight");
            Object.FindAnyObjectByType<GameScreens>().NextOpponent = () => opponent;
            yield return Until(GameScreen.Menu);

            // The buttons come in, and the camera arrives.
            yield return new WaitForSecondsRealtime(1f);
        }

        /// <summary>Waits for a screen, and for the change to it to be over. Nobody watches how the two walk in.</summary>
        public static IEnumerator Until(GameScreen screen)
        {
            var room = Object.FindAnyObjectByType<TrainingRoom>();
            var screens = Object.FindAnyObjectByType<GameScreens>();
            var end = Time.realtimeSinceStartup + LongestWait;
            while (screens.Flow.Current != screen || screens.IsChanging || room.IsEntering)
            {
                if (screens.Flow.Current == screen) room.SkipEntrance();
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), $"{screen} never came, it is {screens.Flow.Current}.");
                yield return null;
            }
        }

        public static IEnumerator Press(Keyboard keyboard, params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }
    }
}
