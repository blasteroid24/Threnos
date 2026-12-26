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
        private const int HomeTicks = 12;

        private GameObject _tamsin;
        private LanternChain _chain;
        private ChainLinks _links;
        private Transform _lantern;
        private Transform _strap;
        private Transform _hand;
        private Fight _fight;

        [SetUp]
        public void SetUp()
        {
            _tamsin = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Threnos/Prefabs/Tamsin.prefab"));
            _chain = _tamsin.GetComponent<LanternChain>();
            _links = _chain.Chain;
            var bones = _tamsin.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            _lantern = bones.Single(bone => bone.name == "Lantern");
            _strap = bones.Single(bone => bone.name == "LanternStrap");
            _hand = bones.Single(bone => bone.name == "Hand.R");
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
            Assert.That(_links.Count, Is.GreaterThan(2));
            Assert.That(Vector3.Distance(_links.PlaceOf(0), _lantern.position), Is.LessThan(0.06f), "Half a link.");

            Until(() => _fight.Fighter.Action == FighterAction.Idle);
            for (var i = 0; i < HomeTicks; i++) Tick();
            ExpectAtTheHip();
        }

        [Test]
        public void ACast_LiesFlatAgainstTheTarget_AndNotInsideThem()
        {
            Tick(Palm);
            Until(() => _fight.Events.Any(e => e.Kind == CombatEventKind.HitLanded));
            for (var i = 0; _fight.Opponent.Frame < 10; i++)
            {
                var middle = GroundSpace.ToWorld(_fight.Opponent.Position);
                Assert.That(Flat(_chain.Place - middle).magnitude, Is.EqualTo(BodyRadius).Within(0.03f), $"tick {i}");
                Assert.That(_chain.Place.y, Is.EqualTo(1.15f).Within(0.03f), $"tick {i}");
                Tick();
            }
        }

        [Test]
        public void AMiss_IsSeenWhereCombatHasIt_AndEndsInTheHand()
        {
            Miss();
            while (_fight.Fighter.LanternComesHome)
            {
                var place = GroundSpace.ToWorld(_fight.Fighter.LanternPlace);
                // The hand is in front of the middle of her body, where combat counts from.
                Assert.That(Flat(_lantern.position - place).magnitude, Is.LessThan(0.75f));
                Tick();
            }

            Assert.That(Vector3.Distance(_lantern.position, _hand.position), Is.LessThan(0.2f));
            for (var i = 0; i <= HomeTicks; i++) Tick();
            ExpectAtTheHip();
        }

        [Test]
        public void ItNeverJumps()
        {
            var most = 0f;
            var before = _lantern.position;
            for (var i = 0; i < 600; i++)
            {
                if (i == 10) _fight.Tick(default, new FighterInput(None, FighterButtons.SidestepLeft));
                Tick(i is 0 or 120 or 260 ? Palm : i is 380 ? Palm | FighterButtons.Down : None);
                most = Mathf.Max(most, Vector3.Distance(before, _lantern.position));
                before = _lantern.position;
            }

            Assert.That(most, Is.InRange(0.2f, 0.5f), "Meters in one tick. The throw covers 2.8 in seven.");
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

        [Test]
        public void AFlare_IsBlownThroughTheLanternInHerHand()
        {
            _fight.FillPower();
            Tick(FighterButtons.Down | FighterButtons.Special);
            Until(() => _fight.Fighter.Frame == 17);
            Assert.That(Vector3.Distance(_lantern.position, _hand.position), Is.LessThan(0.06f));
            Until(() => _fight.Fighter.Action == FighterAction.Idle);
            for (var i = 0; i < HomeTicks; i++) Tick();
            ExpectAtTheHip();
        }

        [Test]
        public void ALongHaul_KeepsTheLanternOnTheBodyInTheAir()
        {
            _fight.FillPower();
            while (_fight.Distance > 1700) Tick(FighterButtons.Forward);
            Tick(FighterButtons.Forward | FighterButtons.Special);
            Until(() => ThrowArc.Carries(_fight.Opponent));
            var body = Vector3.zero;
            for (var i = 0; ThrowArc.Carries(_fight.Opponent); i++)
            {
                body = _hand.position + new Vector3(0.6f, 0.05f * Mathf.Min(i, 20), 0f);
                _fight.Tick(default);
                Show(body);
                if (i > 6) Assert.That(Vector3.Distance(_lantern.position, body), Is.LessThan(0.3f), $"tick {i}");
            }

            Assert.That(_links.Count, Is.GreaterThan(20), "The chain is wound around them.");
        }

        [Test]
        public void EveryLampHome_SwingsThroughTheTargetFourTimes_AndHoldsThem_WithoutAJump()
        {
            var finisher = _fight.Fighter.Data.Finisher;
            _fight.FillPower();
            while (_fight.Distance > 1000) Tick(FighterButtons.Forward);
            Tick(FighterButtons.Special);
            Until(() => _fight.IsInFinisher);
            var before = _lantern.position;
            var most = 0f;
            var strikes = 0;
            while (_fight.Fighter.Action == FighterAction.Finisher && _fight.Fighter.Frame < finisher.BurstFrame)
            {
                Tick();
                most = Mathf.Max(most, Vector3.Distance(before, _lantern.position));
                before = _lantern.position;
                if (_fight.Events.All(e => e.Kind != CombatEventKind.FinisherStrike)) continue;

                strikes++;
                Assert.That(FromMarrow(), Is.LessThan(0.3f), $"strike {strikes}");
            }

            Assert.That(strikes, Is.EqualTo(4));
            Assert.That(most, Is.InRange(0.2f, 0.62f), "Meters in one tick.");
            Assert.That(LanternSwings.TurnsOn(finisher, finisher.BurstFrame), Is.EqualTo(LanternSwings.Turns));
            Until(() => _fight.Fighter.Action == FighterAction.Idle);
            ExpectAtTheHip();
        }

        [Test]
        public void EverySwing_LeavesItsFlameWhereItPasses()
        {
            var finisher = _fight.Fighter.Data.Finisher;
            Assert.That(LanternSwings.FlameCount, Is.EqualTo(finisher.Strikes));
            for (var i = 0; i < finisher.Strikes; i++)
            {
                var flame = LanternSwings.FlameAt(i, Vector3.zero, Vector3.forward);
                var lantern = LanternSwings.At(
                    finisher, LanternSwings.FlameFrame(finisher, i), Vector3.zero, Vector3.forward);
                Assert.That(Vector3.Distance(flame, lantern), Is.LessThan(0.8f), $"flame {i}");
            }
        }

        [Test]
        public void AWoundChain_IsWholeFromTheLanternToTheHand()
        {
            var hand = new Vector3(0f, 1.4f, -1.5f);
            var way = new ChainPath(hand, new Vector3(0f, 1f, -0.32f), 0f, 0f, Vector3.zero, LanternSwings.Turns);
            const float Step = 0.05f;
            var last = way.At(0f);
            for (var from = Step; from < way.Length; from += Step)
            {
                var next = way.At(from);
                Assert.That(Vector3.Distance(last, next), Is.LessThan(Step * 1.4f), $"{from} m from the lantern");
                last = next;
            }

            Assert.That(Vector3.Distance(last, hand), Is.LessThan(Step * 1.4f));
        }

        private void ExpectAtTheHip()
        {
            Assert.That(Vector3.Distance(_lantern.position, _strap.position), Is.EqualTo(0.161f).Within(0.002f));
            Assert.That(_links.Count, Is.Zero);
        }

        private float FromMarrow() => Flat(_lantern.position - GroundSpace.ToWorld(_fight.Opponent.Position)).magnitude;

        private static Vector3 Flat(Vector3 way) => new Vector3(way.x, 0f, way.z);

        private void Miss()
        {
            Tick(Palm);
            for (var i = 0; i < 9; i++) Tick();
            _fight.Tick(default, new FighterInput(None, FighterButtons.SidestepLeft));
            Until(() => _fight.Fighter.LanternComesHome);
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

        private void Show(Vector3? body = null)
        {
            var side = _fight.Fighter;
            _tamsin.transform.SetPositionAndRotation(
                GroundSpace.ToWorld(side.Position),
                Quaternion.LookRotation(GroundSpace.ToWorld(side.Position.To(side.Opponent.Position))));
            _chain.Tick(_fight, side, side.Frame, body);
        }

        private static FighterData Load(string name) =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{name}.json").text);
    }
}
