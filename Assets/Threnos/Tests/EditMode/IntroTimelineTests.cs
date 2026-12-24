using NUnit.Framework;
using Threnos.Game;

namespace Threnos.Tests
{
    public sealed class IntroTimelineTests
    {
        private const float Step = 1f / 60f;

        [Test]
        public void TheName_ComesAfterTheCrack_ThenTheStudio_ThenTheMenu()
        {
            var intro = new IntroTimeline();
            Assert.That((intro.Step, intro.Light, intro.Name, intro.Cover), Is.EqualTo((IntroStep.Name, 0f, 0f, 1f)));
            Run(intro, IntroTimeline.CrackStart - 2f * Step);
            Assert.That((intro.Light, intro.Crack, intro.Name), Is.EqualTo((1f, 0f, 0f)));
            Run(intro, 0.6f);
            Assert.That((intro.Light, intro.Crack, intro.Name, intro.Studio), Is.EqualTo((1f, 1f, 1f, 0f)));

            RunUntil(intro, IntroStep.Dark);
            Assert.That((intro.Light, intro.Name, intro.Studio, intro.Cover), Is.EqualTo((0f, 0f, 0f, 1f)));
            RunUntil(intro, IntroStep.Studio);
            Run(intro, 1f);
            Assert.That((intro.Studio, intro.Name, intro.Cover), Is.EqualTo((1f, 0f, 1f)));
            RunUntil(intro, IntroStep.Lifting);
            Assert.That((intro.Studio, intro.Cover), Is.EqualTo((0f, 1f)));
            RunUntil(intro, IntroStep.Over);
            Assert.That(intro.Cover, Is.Zero);
        }

        [Test]
        public void AllOfIt_TakesLessThanNineSeconds()
        {
            var intro = new IntroTimeline();
            var frames = 0;
            for (; intro.Step != IntroStep.Over; frames++) intro.Advance(Step, true, true);
            Assert.That(frames * Step, Is.InRange(7f, 9f));
        }

        [Test]
        public void TheBell_TollsExactlyOnce()
        {
            var intro = new IntroTimeline();
            var tolls = 0;
            for (var i = 0; i < 600; i++)
            {
                intro.Advance(Step, true, true);
                if (intro.Tolls) tolls++;
            }

            Assert.That(tolls, Is.EqualTo(1));
        }

        [Test]
        public void TheDark_WaitsForTheFight_AndTheStudioForTheGame_WithALineThatSaysSo()
        {
            var intro = new IntroTimeline();
            Run(intro, 30f, fightIsHere: false, gameIsReady: false);
            Assert.That(intro.Step, Is.EqualTo(IntroStep.Dark));
            Run(intro, 1f, gameIsReady: false);
            Assert.That((intro.Step, intro.Line), Is.EqualTo((IntroStep.Studio, 0f)), "No line while the words are read");
            Run(intro, 30f, gameIsReady: false);
            Assert.That((intro.Step, intro.Studio, intro.Line), Is.EqualTo((IntroStep.Studio, 1f, 1f)));
            Run(intro, IntroTimeline.StudioLeaveSeconds + 2f * Step);
            Assert.That((intro.Step, intro.Line), Is.EqualTo((IntroStep.Lifting, 0f)));
        }

        [Test]
        public void ATap_SkipsTheWords_ButNeverTheLoading()
        {
            var intro = new IntroTimeline();
            Run(intro, 0.5f);
            var light = intro.Light;
            intro.Skip();
            intro.Advance(Step, true, false);
            Assert.That(intro.Light, Is.InRange(light * 0.9f, light), "It fades from where it was");
            RunUntil(intro, IntroStep.Studio, gameIsReady: false);
            intro.Skip();
            Run(intro, 5f, gameIsReady: false);
            Assert.That(intro.Step, Is.EqualTo(IntroStep.Studio));
            Run(intro, IntroTimeline.StudioLeaveSeconds + 2f * Step);
            Assert.That(intro.Step, Is.EqualTo(IntroStep.Lifting));
        }

        [Test]
        public void ATap_InTheNameAct_DoesNotSkipTheStudio()
        {
            var intro = new IntroTimeline();
            intro.Skip();
            RunUntil(intro, IntroStep.Studio);
            Run(intro, 1f);
            Assert.That((intro.Step, intro.Studio), Is.EqualTo((IntroStep.Studio, 1f)));
        }

        /// <summary>No fast flashing: nothing that fills the screen changes by more than a twentieth in a frame.</summary>
        [Test]
        public void NothingThatFillsTheScreen_Flashes()
        {
            var intro = new IntroTimeline();
            for (var i = 0; i < 600; i++)
            {
                var (light, cover) = (intro.Light, intro.Cover);
                intro.Advance(Step, true, true);
                Assert.That(intro.Light, Is.EqualTo(light).Within(0.05f));
                Assert.That(intro.Cover, Is.EqualTo(cover).Within(0.05f));
            }
        }

        private static void Run(IntroTimeline intro, float seconds, bool fightIsHere = true, bool gameIsReady = true)
        {
            for (var time = 0f; time < seconds; time += Step) intro.Advance(Step, fightIsHere, gameIsReady);
        }

        private static void RunUntil(IntroTimeline intro, IntroStep step, bool gameIsReady = true)
        {
            for (var i = 0; intro.Step != step; i++)
            {
                Assert.That(i, Is.LessThan(1000), $"{step} never came");
                intro.Advance(Step, true, gameIsReady);
            }
        }
    }
}
