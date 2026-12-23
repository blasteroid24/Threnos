using NUnit.Framework;
using Threnos.Game;
using UnityEngine;

namespace Threnos.Tests
{
    public sealed class CameraJoltTests
    {
        private const int JabHitStop = 3;
        private const int KnockoutHitStop = 24;

        [Test]
        public void ALightHit_LeavesTheViewStill()
        {
            var jolt = new CameraJolt();
            jolt.Hit(JabHitStop, 1f);
            for (var tick = 0; tick < 30; tick++, jolt.Tick()) Assert.That(jolt.Height, Is.Zero, $"Tick {tick}");
        }

        [Test]
        public void AHardHit_NeverBuzzes_AndEndsStill()
        {
            var jolt = new CameraJolt();
            jolt.Hit(KnockoutHitStop, 1f);
            var (turns, before, rising) = (0, jolt.Height, true);
            for (var tick = 0; tick < 30; tick++)
            {
                jolt.Tick();
                if (jolt.Height != before && jolt.Height > before != rising)
                {
                    rising = !rising;
                    turns++;
                }

                before = jolt.Height;
            }

            Assert.That(turns, Is.LessThanOrEqualTo(3), "It swings back softly, it does not shake.");
            Assert.That(jolt.Height, Is.Zero);
        }

        [Test]
        public void AHarderHit_PushesFarther()
        {
            var (kick, knockout) = (new CameraJolt(), new CameraJolt());
            kick.Hit(10, 1f);
            knockout.Hit(KnockoutHitStop, 1f);
            Assert.That(kick.Height, Is.Negative);
            Assert.That(knockout.Height, Is.LessThan(kick.Height));
        }

        [Test]
        public void TurnedOff_NothingMoves_AndTurnedDownItMovesLess()
        {
            var (off, half, full) = (new CameraJolt(), new CameraJolt(), new CameraJolt());
            off.Hit(KnockoutHitStop, 0f);
            half.Hit(KnockoutHitStop, 0.5f);
            full.Hit(KnockoutHitStop, 1f);
            Assert.That(off.Height, Is.Zero);
            Assert.That(Mathf.Abs(half.Height), Is.EqualTo(Mathf.Abs(full.Height) / 2f).Within(1e-5f));
        }
    }
}
