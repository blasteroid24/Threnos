using NUnit.Framework;
using Threnos.Game;
using UnityEngine;

namespace Threnos.Tests
{
    public sealed class BetweenTicksTests
    {
        private Transform _body;
        private Transform _hand;
        private BetweenTicks _between;

        [SetUp]
        public void Build()
        {
            _body = new GameObject("Body").transform;
            _hand = new GameObject("Hand").transform;
            _hand.SetParent(_body, false);
            _between = new BetweenTicks(_body);
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(_body.gameObject);

        [Test]
        public void ABody_IsShownBetweenItsLastTwoTicks()
        {
            Tick(0f, 0f);
            Tick(0.1f, 40f);
            _between.Show(0.25f);

            Assert.That(_body.position.x, Is.EqualTo(0.025f).Within(1e-5f));
            Assert.That(Quaternion.Angle(_hand.localRotation, Quaternion.Euler(0f, 10f, 0f)), Is.LessThan(0.05f));
        }

        [Test]
        public void TheNextTick_GoesOnFromTheRealPose()
        {
            Tick(0f, 0f);
            Tick(0.1f, 40f);
            _between.Show(0.25f);
            _between.PutBack();

            Assert.That(_body.position.x, Is.EqualTo(0.1f));
            Assert.That(Quaternion.Angle(_hand.localRotation, Quaternion.Euler(0f, 40f, 0f)), Is.LessThan(0.05f));
        }

        [Test]
        public void WhoeverIsPutSomewhereElse_IsNeverSeenOnTheWay()
        {
            Tick(0f, 0f);
            Tick(3f, 0f);
            _between.Show(0.5f);
            Assert.That(_body.position.x, Is.EqualTo(3f));

            _between.Forget();
            Tick(3.1f, 0f);
            _between.Show(0.5f);
            Assert.That(_body.position.x, Is.EqualTo(3.1f));
        }

        [Test]
        public void AShot_IsBetweenToo_ButACutStaysACut()
        {
            var before = new FinisherShot(Vector3.zero, Vector3.forward, 30f, 1f, false);
            var moved = new FinisherShot(Vector3.right * 0.1f, Vector3.forward, 32f, 1f, false);
            Assert.That(moved.After(before, 0.5f).Position.x, Is.EqualTo(0.05f).Within(1e-5f));
            Assert.That(moved.After(before, 0.5f).FieldOfView, Is.EqualTo(31f).Within(1e-4f));

            var cut = new FinisherShot(Vector3.right * 4f, Vector3.forward, 30f, 1f, false);
            Assert.That(cut.After(before, 0.5f).Position.x, Is.EqualTo(4f));
            Assert.That(cut.After(default, 0.5f).Position.x, Is.EqualTo(4f));
        }

        private void Tick(float place, float turn)
        {
            _body.position = Vector3.right * place;
            _hand.localRotation = Quaternion.Euler(0f, turn, 0f);
            _between.Take();
        }
    }
}
