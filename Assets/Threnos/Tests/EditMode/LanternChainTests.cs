using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Threnos.Tests
{
    /// <summary>The lantern is seen where combat says it is.</summary>
    public sealed class LanternChainTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const FighterButtons Palm = FighterButtons.Palm;

        /// <summary>Meters from the middle of a body to its front.</summary>
        private const float BodyRadius = 0.18f;
        private const int HomeTicks = 14;

        private GameObject _tamsin;
        private LanternChain _chain;
        private LineRenderer _links;
        private Transform _lantern;
        private Transform _strap;
        private Fight _fight;

        [SetUp]
        public void SetUp()
        {
            _tamsin = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Threnos/Prefabs/Tamsin.prefab"));
            _chain = _tamsin.GetComponent<LanternChain>();
            _links = _tamsin.GetComponentInChildren<LineRenderer>();
            var bones = _tamsin.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            _lantern = bones.Single(bone => bone.name == "Lantern");
            _strap = bones.Single(bone => bone.name == "LanternStrap");
            // Outside Play Mode nobody else calls it.
            typeof(LanternChain).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_chain, null);
            _fight = Fight.Duel(Load("tamsin-rook"), Load("marrow-quill"));
            Show();
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(_tamsin);

        [Test]
        public void AtTheHip_ItHangsOnItsStrap_WithoutAChain() => ExpectAtTheHip();

        [Test]
        public void ACast_TouchesTheTargetOnTheFrameItHits_AndComesHome()
        {
            Tick(Palm);
            Until(() => _fight.Events.Any(e => e.Kind == CombatEventKind.HitLanded));
            Assert.That(_chain.Strikes, Is.True);
            Assert.That(FromMarrow(), Is.EqualTo(BodyRadius).Within(0.02f));
            Assert.That(_links.positionCount, Is.GreaterThan(2));
            Assert.That(Vector3.Distance(_links.GetPosition(_links.positionCount - 1), _lantern.position), Is.LessThan(0.001f));

            Until(() => _fight.Fighter.Action == FighterAction.Idle);
            for (var i = 0; i < HomeTicks; i++) Tick();
            ExpectAtTheHip();
        }

        [Test]
        public void AMiss_LeavesItStandingOnTheFloor_WhereCombatPlantedIt()
        {
            Miss();
            for (var i = 0; i < 20; i++) Tick();
            var place = GroundSpace.ToWorld(_fight.Fighter.LanternPlace);
            Assert.That(Flat(_lantern.position - place).magnitude, Is.LessThan(0.001f));
            Assert.That(_chain.Place.y, Is.InRange(0.1f, 0.25f));

            while (_fight.Fighter.LanternIsPlanted) Tick();
            for (var i = 0; i <= HomeTicks; i++) Tick();
            ExpectAtTheHip();
        }

        [Test]
        public void AReel_BringsItHome()
        {
            Miss();
            Until(() => _fight.Fighter.Action == FighterAction.Idle);
            Tick(Palm);
            Until(() => _fight.Fighter.Action == FighterAction.Idle);
            ExpectAtTheHip();
        }

        [Test]
        public void ItNeverJumps()
        {
            var most = 0f;
            var before = _lantern.position;
            for (var i = 0; i < 600; i++)
            {
                if (i == 3) _fight.Tick(default, new FighterInput(None, FighterButtons.SidestepLeft));
                Tick(i is 0 or 120 or 260 ? Palm : None);
                most = Mathf.Max(most, Vector3.Distance(before, _lantern.position));
                before = _lantern.position;
            }

            Assert.That(most, Is.InRange(0.2f, 0.5f), "Meters in one tick. The throw covers 2.4 in seven.");
        }

        [Test]
        public void ItAllocatesNothing()
        {
            Miss();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 60; i++) _chain.Tick(_fight, _fight.Fighter, _fight.Fighter.Frame);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        [Test]
        public void AThrow_StartsAndEndsWhereCombatSays_AndGoesOverAHead()
        {
            var (from, to) = (new Vector3(1f, 0f, 0f), new Vector3(-1f, 0f, 0f));
            Assert.That(ThrowArc.At(from, to, 0f), Is.EqualTo(from));
            Assert.That(ThrowArc.At(from, to, ThrowArc.Ticks), Is.EqualTo(to));
            Assert.That(ThrowArc.At(from, to, ThrowArc.Ticks / 2f).y, Is.GreaterThan(1.4f));
        }

        private void ExpectAtTheHip()
        {
            Assert.That(Vector3.Distance(_lantern.position, _strap.position), Is.EqualTo(0.161f).Within(0.002f));
            Assert.That(_links.positionCount, Is.Zero);
        }

        private float FromMarrow() => Flat(_lantern.position - GroundSpace.ToWorld(_fight.Opponent.Position)).magnitude;

        private static Vector3 Flat(Vector3 way) => new Vector3(way.x, 0f, way.z);

        private void Miss()
        {
            Tick(Palm);
            _fight.Tick(default, new FighterInput(None, FighterButtons.SidestepLeft));
            Until(() => _fight.Fighter.LanternIsPlanted);
        }

        private void Until(Func<bool> done)
        {
            for (var i = 0; !done(); i++)
            {
                Assert.That(i, Is.LessThan(200), "It never happened.");
                Tick();
            }
        }

        private void Tick(FighterButtons press = None)
        {
            _fight.Tick(new FighterInput(press, press));
            Show();
        }

        private void Show()
        {
            var side = _fight.Fighter;
            _tamsin.transform.SetPositionAndRotation(
                GroundSpace.ToWorld(side.Position),
                Quaternion.LookRotation(GroundSpace.ToWorld(side.Position.To(side.Opponent.Position))));
            _chain.Tick(_fight, side, side.Frame);
        }

        private static FighterData Load(string name) =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{name}.json").text);
    }
}
