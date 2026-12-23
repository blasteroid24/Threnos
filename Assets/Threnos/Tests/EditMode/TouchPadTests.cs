using NUnit.Framework;
using Threnos.Game;
using UnityEngine;

namespace Threnos.Tests
{
    public sealed class TouchPadTests
    {
        private const float StickRadius = 100f;
        private const float ButtonRadius = 50f;

        private static readonly Vector2 Thumb = new Vector2(200f, 700f);
        private static readonly Vector2 LightAt = new Vector2(1000f, 700f);
        private static readonly Vector2 HeavyAt = new Vector2(1110f, 700f);

        private TouchPad _pad;

        [SetUp]
        public void PlaceTheControls()
        {
            _pad = new TouchPad { StickZone = new Rect(0f, 400f, 500f, 600f) };
            _pad.Stick.Place(new Vector2(150f, 800f), StickRadius);
            _pad.Light.Place(LightAt, ButtonRadius);
            _pad.Heavy.Place(HeavyAt, ButtonRadius);
        }

        // Degrees clockwise from the right, as seen on the screen.
        [TestCase(0f, "right")]
        [TestCase(180f, "left")]
        [TestCase(90f, "down")]
        [TestCase(50f, "right down")]
        [TestCase(130f, "left down")]
        [TestCase(-90f, "sidestep")]
        [TestCase(-60f, "sidestep")]
        [TestCase(-30f, "right")]
        [TestCase(25f, "right", Description = "A drooping thumb still only walks.")]
        [TestCase(155f, "left", Description = "A drooping thumb still only walks.")]
        public void Stick_ReadsTheDirection(float degrees, string expected)
        {
            _pad.Press(0, Thumb);
            Push(degrees, 0.9f);

            Assert.That(Directions(), Is.EqualTo(expected));
        }

        [Test]
        public void Stick_IgnoresASmallPush()
        {
            _pad.Press(0, Thumb);
            Push(0f, 0.25f);

            Assert.That(Directions(), Is.Empty);
        }

        [Test]
        public void Stick_IsDraggedAlong_SoTurningAroundIsQuick()
        {
            _pad.Press(0, Thumb);
            _pad.Move(0, Thumb + Vector2.right * 300f);
            Assert.That(_pad.Stick.Center.x, Is.EqualTo(Thumb.x + 200f).Within(0.01f));

            _pad.Move(0, Thumb + Vector2.right * 160f);
            Assert.That(Directions(), Is.EqualTo("left"));
        }

        [Test]
        public void AWobblingThumb_DoesNotPressTheSameWayTwice()
        {
            _pad.Press(0, Thumb);
            Push(0f, 0.35f);
            Assert.That(Directions(), Is.EqualTo("right"));

            Push(0f, 0.1f);
            Push(0f, 0.45f);
            Assert.That(Directions(), Is.Empty);

            Push(0f, 0.6f);
            Assert.That(Directions(), Is.EqualTo("right"));
        }

        [Test]
        public void TurningAround_OrLiftingTheThumb_NeedsOnlyASmallPush()
        {
            _pad.Press(0, Thumb);
            Push(0f, 0.9f);
            Push(180f, 0.35f);
            Assert.That(Directions(), Is.EqualTo("left"));

            _pad.Release(0);
            _pad.Press(0, Thumb);
            Push(180f, 0.35f);
            Assert.That(Directions(), Is.EqualTo("left"));
        }

        [Test]
        public void HoldingTheStickUp_SidestepsOnce_UntilItComesBack()
        {
            _pad.Press(0, Thumb);
            Push(-90f, 0.9f);
            Assert.That(_pad.Stick.WasPushedUp, Is.True);

            // A thumb trembling at the edge of "up" must not sidestep again.
            foreach (var strength in new[] { 0.9f, 0.45f, 0.6f })
            {
                NextFrame();
                Push(-90f, strength);
                Assert.That(_pad.Stick.WasPushedUp, Is.False);
            }

            NextFrame();
            Push(-90f, 0.1f);
            Push(-90f, 0.9f);
            Assert.That(_pad.Stick.WasPushedUp, Is.True);
        }

        [Test]
        public void LiftingTheThumb_StopsTheStick()
        {
            _pad.Press(0, Thumb);
            Push(0f, 0.9f);
            _pad.Release(0);

            Assert.That(Directions(), Is.Empty);
            Assert.That(_pad.StickIsHeld, Is.False);
        }

        [Test]
        public void ButtonsWork_WhileTheStickIsHeld()
        {
            _pad.Press(0, Thumb);
            Push(0f, 0.9f);
            _pad.Press(1, HeavyAt);

            Assert.That(Directions(), Is.EqualTo("right"));
            Assert.That(_pad.Heavy.WasPressed, Is.True);
            Assert.That(_pad.Light.IsHeld, Is.False);
        }

        [Test]
        public void APress_CountsForOneFrame_AndTheHoldLasts()
        {
            _pad.Press(0, LightAt);
            NextFrame();
            Assert.That(_pad.Light.WasPressed, Is.False);
            Assert.That(_pad.Light.IsHeld, Is.True);

            _pad.Release(0);
            Assert.That(_pad.Light.IsHeld, Is.False);
        }

        [Test]
        public void ATapWithinOneFrame_StillCounts()
        {
            _pad.Press(0, LightAt);
            _pad.Release(0);

            Assert.That(_pad.Light.WasPressed, Is.True);
            Assert.That(_pad.Light.IsHeld, Is.False);
        }

        [Test]
        public void TwoFingersOnOneButton_PressItTwice()
        {
            _pad.Press(0, LightAt);
            NextFrame();
            _pad.Press(1, LightAt);
            Assert.That(_pad.Light.WasPressed, Is.True);

            _pad.Release(0);
            Assert.That(_pad.Light.IsHeld, Is.True);
        }

        [Test]
        public void ATouchBesideAButton_PressesTheNearestOne()
        {
            _pad.Press(0, LightAt + Vector2.left * (ButtonRadius * 1.2f));
            Assert.That(_pad.Light.IsHeld, Is.True);

            _pad.Press(1, Vector2.Lerp(LightAt, HeavyAt, 0.55f));
            Assert.That(_pad.Heavy.IsHeld, Is.True);
        }

        [Test]
        public void ATouchFarFromEverything_DoesNothing()
        {
            _pad.Press(0, new Vector2(800f, 200f));

            Assert.That(_pad.StickIsHeld, Is.False);
            foreach (var button in _pad.Buttons) Assert.That(button.IsHeld, Is.False);
        }

        [Test]
        public void AFingerThatSlidesOffIntoNothing_KeepsItsButton()
        {
            _pad.Press(0, LightAt);
            NextFrame();
            _pad.Move(0, LightAt + Vector2.up * (ButtonRadius * 3f));

            Assert.That(_pad.Light.IsHeld, Is.True);
            Assert.That(_pad.Light.WasPressed, Is.False);
        }

        [Test]
        public void AThumbThatRollsOntoAnotherButton_PressesIt_OncePerRoll()
        {
            _pad.Press(0, LightAt);
            NextFrame();
            _pad.Move(0, HeavyAt);
            Assert.That(_pad.Heavy.WasPressed, Is.True);
            Assert.That(_pad.Light.IsHeld, Is.False);

            NextFrame();
            _pad.Move(0, HeavyAt + Vector2.right * 5f);
            Assert.That(_pad.Heavy.WasPressed, Is.False);

            NextFrame();
            _pad.Move(0, LightAt);
            Assert.That(_pad.Light.WasPressed, Is.True);
            _pad.Release(0);
            Assert.That(_pad.Light.IsHeld || _pad.Heavy.IsHeld, Is.False);
        }

        /// <summary>A thumb resting on the edge of one button trembles, and that must not press the next one.</summary>
        [Test]
        public void ARoll_CountsOnlyInsideTheOtherButton()
        {
            _pad.Press(0, LightAt);
            NextFrame();
            _pad.Move(0, HeavyAt + Vector2.left * (ButtonRadius * 1.05f));
            Assert.That(_pad.Heavy.WasPressed, Is.False);
            Assert.That(_pad.Light.IsHeld, Is.True);
        }

        [Test]
        public void AThumbOnTheStick_NeverRollsOntoAButton()
        {
            _pad.Press(0, Thumb);
            _pad.Move(0, LightAt);
            Assert.That(_pad.Light.IsHeld, Is.False);
        }

        /// <summary>The four fight buttons as they lie on the screen: 150 from the middle, with a radius of 90.</summary>
        [Test]
        public void EveryTouchBetweenTheFourButtons_PressesOne()
        {
            var middle = new Vector2(2000f, 700f);
            _pad.Light.Place(middle + Vector2.left * 150f, 90f);
            _pad.Heavy.Place(middle + Vector2.up * 150f, 90f);
            _pad.Palm.Place(middle + Vector2.right * 150f, 90f);
            _pad.Special.Place(middle + Vector2.down * 150f, 90f);
            for (var x = -150; x <= 150; x += 10)
            {
                for (var y = -150 + Mathf.Abs(x); y <= 150 - Mathf.Abs(x); y += 10)
                {
                    _pad.StartFrame();
                    _pad.Press(0, middle + new Vector2(x, y));
                    var isPressed = _pad.Light.WasPressed || _pad.Heavy.WasPressed || _pad.Palm.WasPressed || _pad.Special.WasPressed;
                    Assert.That(isPressed, Is.True, $"{x}, {y} from the middle");
                }
            }
        }

        [TestCase(0f, "right")]
        [TestCase(180f, "left")]
        [TestCase(90f, "down")]
        public void AShakyThumb_DoesNotLetGoOfItsDirection(float degrees, string expected)
        {
            _pad.Press(0, Thumb);
            Push(degrees, 0.35f);
            Assert.That(Directions(), Is.EqualTo(expected));
            Push(degrees, 0.22f);
            Assert.That(Directions(), Is.EqualTo(expected), "That was only a tremble.");
            Push(degrees, 0.1f);
            Assert.That(Directions(), Is.Empty);
            Push(degrees, 0.22f);
            Assert.That(Directions(), Is.Empty, "A new push has to be a clear one.");
        }

        [Test]
        public void ASecondThumb_DoesNotTakeTheStick()
        {
            _pad.Press(0, Thumb);
            Push(0f, 0.9f);
            _pad.Press(1, Thumb + Vector2.up * 90f);
            _pad.Release(1);

            Assert.That(Directions(), Is.EqualTo("right"));
        }

        private void NextFrame() => _pad.StartFrame();

        private void Push(float degrees, float strength)
        {
            var angle = degrees * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            _pad.Move(0, _pad.Stick.Center + direction * (strength * StickRadius));
        }

        private string Directions()
        {
            var stick = _pad.Stick;
            var words = (stick.Left ? "left " : "") + (stick.Right ? "right " : "") + (stick.Down ? "down " : "") +
                (stick.WasPushedUp ? "sidestep" : "");
            return words.Trim();
        }
    }
}
