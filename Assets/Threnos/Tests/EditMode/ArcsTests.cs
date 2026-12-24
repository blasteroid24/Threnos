using System;
using NUnit.Framework;
using Threnos.Game;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Threnos.Tests
{
    /// <summary>The lines of electricity, ticked by hand.</summary>
    public sealed class ArcsTests
    {
        private const int Life = 12;
        private GameObject _place;
        private Arcs _arcs;
        private Mesh _mesh;

        [SetUp]
        public void Make()
        {
            _place = new GameObject("Place");
            _arcs = new Arcs(_place.transform, null);
            _mesh = _place.GetComponentInChildren<MeshFilter>().sharedMesh;
        }

        [TearDown]
        public void Remove()
        {
            Object.DestroyImmediate(_mesh);
            Object.DestroyImmediate(_place);
        }

        [Test]
        public void AnArc_RunsFromEndToEnd_AndIsGoneAfterItsLife()
        {
            _arcs.Strike(Vector3.zero, Vector3.up, 0.02f, Life, Color.blue);
            _arcs.Upload(1f);

            Assert.That(_mesh.vertices[0], Is.EqualTo(Vector3.zero));
            Assert.That(_mesh.vertices[16], Is.EqualTo(Vector3.up));
            for (var i = 0; i < Life - 1; i++) _arcs.Tick();
            Assert.That(_arcs.Count, Is.EqualTo(1));
            _arcs.Tick();
            Assert.That(_arcs.Count, Is.Zero);
        }

        /// <summary>Light that blinks fast is bad for some eyes.</summary>
        [Test]
        public void AnArc_OnlyFades_AndNeverGetsBrighterAgain()
        {
            _arcs.Strike(Vector3.zero, Vector3.up, 0.02f, Life, Color.blue);
            var before = float.MaxValue;
            for (var i = 0; i < Life - 1; i++)
            {
                _arcs.Upload(1f);
                Assert.That(_mesh.colors[0].a, Is.LessThan(before));
                before = _mesh.colors[0].a;
                _arcs.Tick();
            }
        }

        [Test]
        public void WithFewerFlashes_ItIsFainter()
        {
            _arcs.Strike(Vector3.zero, Vector3.up, 0.02f, Life, Color.blue);
            _arcs.Upload(HitEffects.LightLeft(0f));

            Assert.That(_mesh.colors[0].a, Is.EqualTo(HitEffects.LightLeft(0f)).Within(0.01f).And.LessThan(0.5f));
        }

        [Test]
        public void ADischarge_StaysWithinItsLength()
        {
            const float Length = 0.5f;
            _arcs.Discharge(Vector3.up, Vector3.forward, 9, Length, 0.03f, Life, Color.blue);
            _arcs.Upload(1f);

            // The jags and the forks reach a little farther than the straight line.
            foreach (var place in _mesh.vertices)
                if (place != Vector3.zero) Assert.That(Vector3.Distance(place, Vector3.up), Is.LessThan(Length * 1.5f));
        }

        [Test]
        public void Arcs_AllocateNothing()
        {
            Run();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 60; i++) Run();

            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        private void Run()
        {
            _arcs.Discharge(Vector3.up, Vector3.forward, 5, 0.3f, 0.02f, Life, Color.blue);
            _arcs.Tick();
            _arcs.Upload(1f);
        }
    }
}
