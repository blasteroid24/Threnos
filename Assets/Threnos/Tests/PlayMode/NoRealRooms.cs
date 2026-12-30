using NUnit.Framework;
using Threnos.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Threnos.Tests
{
    /// <summary>The menu signs the player in at Unity's services. In tests it finds made-up ones, so none of them needs the internet.</summary>
    [SetUpFixture]
    public sealed class NoRealRooms
    {
        /// <summary>Those of the scene that was opened last.</summary>
        internal static MadeUpRooms Last { get; private set; }

        internal static MadeUpAccount LastAccount { get; private set; }

        internal static MadeUpAchievements LastAchievements { get; private set; }

        [OneTimeSetUp]
        public void Begin() => SceneManager.sceneLoaded += Replace;

        [OneTimeTearDown]
        public void End() => SceneManager.sceneLoaded -= Replace;

        /// <summary>The screens are awake by now, but the menu is not shown yet.</summary>
        private static void Replace(Scene scene, LoadSceneMode mode)
        {
            var screens = Object.FindAnyObjectByType<GameScreens>();
            if (screens == null || scene != screens.gameObject.scene) return;

            Last = new MadeUpRooms(MadeUpLine.Pair().Item1);
            screens.Friend.Rooms = Last;
            LastAccount = new MadeUpAccount();
            screens.Account.Account = LastAccount;
            LastAchievements = new MadeUpAchievements();
            screens.Achievements = new AchievementPlay(LastAchievements, Achievement.ListFrom(MadeUpAchievements.File),
                screens.Account.Progress, Object.FindAnyObjectByType<TrainingHud>().Texts);
        }
    }
}
