using NUnit.Framework;
using Threnos.Game;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Standing feet stay on the floor, and hips that have weight.</summary>
    public sealed class FootPlanterTests
    {
        private const float Speed = 0.05f;

        private FootPlanter _feet;

        [SetUp]
        public void SetUp() => _feet = new FootPlanter();

        [Test]
        public void AFootOnTheFloor_StaysThere_WhenTheClipPullsItAway()
        {
            for (var tick = 0; tick < 6; tick++)
            {
                // The clip lets it slip by a centimeter for each tick.
                var clip = Down(0.1f, tick * 0.01f);
                _feet.Tick(FootRule.Steps, clip, Down(-0.1f, 0f));
                Assert.That((clip.Ball + _feet.Of(0).Way).z, Is.Zero.Within(1e-5f));
            }
        }

        [Test]
        public void FeetInTheWrongPlace_GetThereOneAfterTheOther_AndAreLifted()
        {
            var (left, right) = (Down(0.1f, 0f), Down(-0.1f, 0f));
            _feet.Take(Down(0.1f, 0.4f), Down(-0.1f, 0.3f), left, right);
            var highest = new float[2];
            var before = new[] { 0.4f, 0.3f };
            for (var tick = 0; tick < 3 * FootPlanter.StepTicks; tick++)
            {
                _feet.Tick(FootRule.Stands, left, right);
                for (var foot = 0; foot < 2; foot++)
                {
                    var way = _feet.Of(foot).Way;
                    if (way.y < 0.005f)
                        Assert.That(way.z, Is.EqualTo(before[foot]).Within(0.02f), $"Foot {foot} slides on tick {tick}");
                    if (tick == 1) Assert.That(_feet.Of(1).Way.z, Is.EqualTo(0.3f).Within(1e-5f), "The nearer one waits.");
                    highest[foot] = Mathf.Max(highest[foot], way.y);
                    before[foot] = way.z;
                }
            }

            Assert.That(before, Is.All.EqualTo(0f).Within(1e-5f));
            Assert.That(highest, Is.All.GreaterThan(0.03f));
        }

        /// <summary>The body is driven 48 cm along -z, as by a heavy kick, and faces +z with the right foot behind.</summary>
        [Test]
        public void FeetThatCatchABlow_StepWithTheFarOneFirst_AndNeverSlide()
        {
            var push = 0.48f;
            var gone = 0f;
            var before = new float[2];
            var steps = new int[2];
            var wasUp = new bool[2];
            _feet.Tick(FootRule.Steps, Down(-0.1f, 0.3f), Down(0.1f, -0.3f));
            before[0] = 0.3f;
            before[1] = -0.3f;
            for (var tick = 1; tick <= 40; tick++)
            {
                gone += push * 0.25f;
                push *= 0.75f;
                var clips = new[] { Down(-0.1f, 0.3f - gone), Down(0.1f, -0.3f - gone) };
                _feet.Tick(FootRule.Catches, clips[0], clips[1]);
                for (var foot = 0; foot < 2; foot++)
                {
                    var now = clips[foot].Ball.z + _feet.Of(foot).Way.z;
                    var isUp = _feet.Of(foot).Way.y > 0.004f;
                    if (isUp && steps[foot] == 0) steps[foot] = tick;
                    // The tick on which it comes down is still a part of the step.
                    if (!isUp && !wasUp[foot]) Assert.That(now, Is.EqualTo(before[foot]).Within(0.03f), $"Foot {foot} slides on tick {tick}");
                    before[foot] = now;
                    wasUp[foot] = isUp;
                }
            }

            Assert.That(steps[1], Is.GreaterThan(0).And.LessThan(steps[0]), "The far foot does not go first.");
            Assert.That(before[0], Is.EqualTo(0.3f - gone).Within(0.09f));
            Assert.That(before[1], Is.EqualTo(-0.3f - gone).Within(0.09f));
        }

        [Test]
        public void FeetThatCatchALightBlow_StayWhereTheyAre()
        {
            var clip = Down(0.1f, 0f);
            _feet.Tick(FootRule.Steps, clip, Down(-0.1f, 0f));
            for (var tick = 0; tick < 12; tick++) _feet.Tick(FootRule.Catches, Down(0.1f, -0.07f), Down(-0.1f, -0.07f));
            Assert.That(_feet.Of(0).Way.z, Is.EqualTo(0.07f).Within(1e-5f));
            Assert.That(_feet.Of(1).Way.z, Is.EqualTo(0.07f).Within(1e-5f));
        }

        [Test]
        public void AFootThatIsTurnedTooFar_AlsoSteps()
        {
            var (left, right) = (Down(0.1f, 0f), Down(-0.1f, 0f));
            _feet.Take(new FootPlanter.Stand(left.Ball, 350f, true), right, left, right);
            _feet.Tick(FootRule.Stands, left, right);
            Assert.That(_feet.Of(0).Turn, Is.LessThan(0f).And.GreaterThan(-10f));
            for (var tick = 0; tick < FootPlanter.StepTicks; tick++) _feet.Tick(FootRule.Stands, left, right);
            Assert.That(_feet.Of(0).Turn, Is.Zero.Within(1e-4f));
        }

        [Test]
        public void AFootThatTheClipLifts_LosesItsDistanceInTheAir()
        {
            _feet.Take(Down(0.1f, 0.2f), Down(-0.1f, 0f), Down(0.1f, 0f), Down(-0.1f, 0f));
            for (var tick = 0; tick < 10; tick++) _feet.Tick(FootRule.Steps, Up(0.1f, 0f), Down(-0.1f, 0f));
            _feet.Tick(FootRule.Steps, Down(0.1f, 0f), Down(-0.1f, 0f));
            Assert.That(_feet.Of(0).Way.magnitude, Is.Zero.Within(1e-5f));
        }

        [Test]
        public void AFootThatSwingsLowOverTheFloor_DoesNotStopBeforeTheClipDoes()
        {
            const float PerTick = 0.12f;
            _feet.Tick(FootRule.Steps, Up(0.1f, 0f), Down(-0.1f, 0f));
            for (var tick = 1; tick <= 10; tick++) _feet.Tick(FootRule.Steps, Up(0.1f, tick * PerTick), Down(-0.1f, 0f));
            for (var tick = 11; tick <= 12; tick++)
            {
                // Low enough to stand, but still under way.
                _feet.Tick(FootRule.Steps, Down(0.1f, tick * PerTick), Down(-0.1f, 0f));
                Assert.That(_feet.Of(0).Way.magnitude, Is.Zero.Within(1e-4f), $"Tick {tick}");
            }
        }

        [Test]
        public void AFootInTheAir_KeepsItsSpeed_WhenAnotherClipStarts()
        {
            const float PerTick = 0.1f;
            for (var tick = 0; tick <= 10; tick++) _feet.Tick(FootRule.Steps, Up(0.1f, tick * PerTick), Down(-0.1f, 0f));
            var (shown, goal) = (Up(0.1f, 10 * PerTick), Down(0.1f, 1.3f));
            _feet.Take(shown, Down(-0.1f, 0f), goal, Down(-0.1f, 0f));
            var before = shown.Ball.z;
            for (var tick = 0; tick < FootPlanter.StepTicks; tick++)
            {
                _feet.Tick(FootRule.Stands, goal, Down(-0.1f, 0f));
                var now = goal.Ball.z + _feet.Of(0).Way.z;
                if (tick == 0) Assert.That(now - before, Is.InRange(0.06f, 0.12f), "It stops in the air.");
                Assert.That(now - before, Is.InRange(-0.001f, 0.12f), $"Tick {tick}");
                before = now;
            }

            Assert.That(before, Is.EqualTo(1.3f).Within(1e-4f));
        }

        /// <summary>As in a dash right after a tap: the foot still steps to its place when the dash takes it along.</summary>
        [Test]
        public void AStepThatTheClipTakesOver_DoesNotEndInTheAir()
        {
            const float PerTick = 0.12f;
            var right = Down(-0.1f, 0f);
            _feet.Take(Up(0.1f, 0.1f), right, Down(0.1f, 0f), right);
            for (var tick = 1; tick <= 3; tick++) _feet.Tick(FootRule.Steps, Down(0.1f, 0f), right);
            var before = float.NaN;
            for (var tick = 1; tick <= 12; tick++)
            {
                var clip = Up(0.1f, tick * PerTick);
                _feet.Tick(FootRule.Steps, clip, right);
                var now = clip.Ball.z + _feet.Of(0).Way.z;
                if (tick > 2) Assert.That(now - before, Is.GreaterThan(0.05f), $"Tick {tick}");
                before = now;
            }
        }

        /// <summary>After a kick the body still glides back while the foot of the clip already stands.</summary>
        [Test]
        public void AFootThatComesDownInAStrike_StandsAtOnce_WhileTheBodyIsCarried()
        {
            const float PerTick = 0.04f;
            var right = Down(-0.1f, 0f);
            var carried = Vector3.back * PerTick;
            _feet.Take(Up(0.1f, 0f), right, Up(0.1f, 0f), right);
            _feet.Tick(FootRule.Steps, Up(0.1f, 0f), right);
            var stands = float.NaN;
            for (var tick = 1; tick <= 6; tick++)
            {
                var clip = Down(0.1f, -tick * PerTick);
                _feet.Tick(FootRule.Steps, clip, right, carried);
                var now = clip.Ball.z + _feet.Of(0).Way.z;
                if (tick > 1) Assert.That(now, Is.EqualTo(stands).Within(0.0001f), $"Tick {tick}");
                stands = now;
            }
        }

        [Test]
        public void TheHips_StayBackAtTheStart_RunOnAtTheEnd_AndComeToRest()
        {
            var weight = new BodyWeight();
            weight.Tick(Vector3.zero);
            for (var tick = 0; tick < 5; tick++) weight.Tick(Vector3.forward * Speed);
            Assert.That(weight.Shift.z, Is.InRange(-0.09f, -0.03f));
            for (var tick = 0; tick < 50; tick++) weight.Tick(Vector3.forward * Speed);
            Assert.That(weight.Shift.magnitude, Is.LessThan(0.002f), "An even walk pulls nothing.");
            for (var tick = 0; tick < 5; tick++) weight.Tick(Vector3.zero);
            Assert.That(weight.Shift.z, Is.InRange(0.03f, 0.09f));
            for (var tick = 0; tick < 50; tick++) weight.Tick(Vector3.zero);
            Assert.That(weight.Shift.magnitude, Is.LessThan(0.002f));
        }

        [Test]
        public void ComingOutOfAStrike_PushesNobody()
        {
            var weight = new BodyWeight();
            weight.Tick(Vector3.forward * Speed);
            Assert.That(weight.Shift, Is.EqualTo(Vector3.zero));
        }

        private static FootPlanter.Stand Down(float x, float z) => new FootPlanter.Stand(new Vector3(x, 0.02f, z), 0f, true);

        private static FootPlanter.Stand Up(float x, float z) => new FootPlanter.Stand(new Vector3(x, 0.1f, z), 0f, false);
    }
}
