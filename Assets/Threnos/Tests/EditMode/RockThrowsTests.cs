using System;
using System.Reflection;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Threnos.Tests
{
    /// <summary>Bako's rocks as they are shown, next to a real fight.</summary>
    public sealed class RockThrowsTests
    {
        private const FighterButtons TwoStones = FighterButtons.Special | FighterButtons.Down;
        private const FighterButtons Boulder = FighterButtons.Special | FighterButtons.Forward;
        private static readonly Vector3 NoHands = new Vector3(0f, -9f, 0f);

        private GameObject _place;
        private Rubble _rubble;
        private FloorCracks _cracks;
        private StoneDust _dust;
        private RockThrows _throws;
        private Fight _fight;

        private FighterState Bako => _fight.Fighter;
        private FighterState Marrow => _fight.Opponent;

        [SetUp]
        public void Make()
        {
            _place = new GameObject("Place");
            _dust = new StoneDust(_place.transform, null);
            _cracks = new FloorCracks(_place.transform, null);
            _rubble = new Rubble(_place.transform, null, _dust);
            _throws = new RockThrows(_rubble, _cracks, _dust);
            _fight = Fight.Duel(Load("bako-thorne"), Load("marrow-quill"));
            _fight.FillPowerOfBoth();
        }

        [TearDown]
        public void Remove()
        {
            foreach (var filter in _place.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(filter.sharedMesh);
            Object.DestroyImmediate(_place);
        }

        [Test]
        public void TwoStones_ComeUpOnFrameNine_AndLeaveOneByOne()
        {
            Tick(TwoStones);
            RunTo(8);
            Assert.That(_throws.HeldCount, Is.Zero);
            Assert.That(_cracks.Count, Is.Zero);
            Tick();
            Assert.That(_throws.HeldCount, Is.EqualTo(2));
            Assert.That(_cracks.Count, Is.EqualTo(3), "Under his foot and under both.");
            RunTo(20);
            Assert.That(_throws.HeldCount, Is.EqualTo(2));
            Tick();
            Assert.That(_throws.HeldCount, Is.EqualTo(1));
            Assert.That(_rubble.Shown, Is.EqualTo(2), "One flies, one hangs.");
            RunTo(37);
            Assert.That(_throws.HeldCount, Is.Zero);
        }

        [Test]
        public void TheBoulder_NeedsRoomInThePicture_OnlyWhileItIsUp()
        {
            Tick(Boulder);
            RunTo(9);
            Assert.That(_throws.HeldCount, Is.EqualTo(1));
            Assert.That(_throws.Headroom, Is.GreaterThan(0.5f));
            RunTo(33);
            Assert.That(_throws.HeldCount, Is.Zero);
            Assert.That(_rubble.Shown, Is.EqualTo(1));
            RunTo(39);
            Assert.That(_throws.Headroom, Is.Zero);
        }

        [Test]
        public void HitBeforeHeThrows_TheBoulderFallsApart()
        {
            Tick(Boulder);
            RunTo(32);
            var loose = _rubble.Count;
            Set(Bako, nameof(FighterState.Action), FighterAction.HitStun);
            Show();

            Assert.That(_throws.HeldCount, Is.Zero);
            Assert.That(_rubble.Shown, Is.Zero);
            Assert.That(_rubble.Count, Is.GreaterThanOrEqualTo(loose + 18), "Its 18 pieces.");
            Assert.That(_throws.HasHit, Is.False);
        }

        [Test]
        public void ACleanHit_LeavesFarMorePieces_ThanAGuard()
        {
            var clean = PiecesOfTheFirstHit(CombatEventKind.HitLanded, default);
            Remove();
            Make();
            var guarded = PiecesOfTheFirstHit(CombatEventKind.HitBlocked, new FighterInput(FighterButtons.Back, FighterButtons.None));

            // The one that still hangs can lose a splinter on the same tick.
            Assert.That(clean, Is.InRange(8 + 14, 8 + 14 + 1));
            Assert.That(guarded, Is.InRange(2 + 6, 2 + 6 + 1), "Two halves and a few splinters.");
        }

        [Test]
        public void ARockThatMeetsNobody_FallsApart_AndHitsNothing()
        {
            Tick(Boulder);
            RunTo(34);
            Assert.That(_rubble.Shown, Is.EqualTo(1));
            Put(Marrow, new GroundPosition(0, 2500));
            var pieces = 0;
            for (var i = 0; _rubble.Shown > 0; i++)
            {
                Assert.That(i, Is.LessThan(60));
                pieces = _rubble.Count;
                Tick();
                Assert.That(_throws.HasHit, Is.False);
            }

            Assert.That(_rubble.Count, Is.GreaterThan(pieces + 10));
        }

        /// <summary>It is still over his own head when it lands on somebody that close.</summary>
        [Test]
        public void ABoulderFromCloseBy_BreaksOnTheBody_NotAboveIt()
        {
            Put(Marrow, new GroundPosition(Bako.Position.X + 1000, Bako.Position.Z));
            Tick(Boulder);
            for (var i = 0; !_throws.HasHit; i++)
            {
                Assert.That(i, Is.LessThan(90));
                Tick();
            }

            Assert.That(_throws.Place.y, Is.LessThan(1.65f));
        }

        /// <summary>Combat reports the throw of the second one, which is not a hit of the first.</summary>
        [Test]
        public void ARockThatEndsWhileTheNextIsThrown_HitsNothing()
        {
            Put(Bako, new GroundPosition(200, 0));
            Put(Marrow, new GroundPosition(1700, 0));
            Tick(TwoStones);
            RunTo(22);
            Put(Marrow, new GroundPosition(200, 2500));
            RunTo(36);
            Assert.That(Bako.Rocks[0].IsFlying && Bako.Rocks[0].Index == 0, Is.True);
            Tick();

            Assert.That(Happened(CombatEventKind.RockThrown), Is.True);
            Assert.That(Bako.Rocks[0].Index == 0 && Bako.Rocks[0].IsFlying, Is.False, "The first one is gone.");
            Assert.That(_throws.HasHit, Is.False);
        }

        [Test]
        public void Forgetting_LeavesNothing()
        {
            Tick(TwoStones);
            RunTo(26);
            _throws.Forget();
            _rubble.Clear();
            _fight.Reset();
            Show();

            Assert.That(_throws.HeldCount, Is.Zero);
            Assert.That(_rubble.Shown, Is.Zero);
            Assert.That(_rubble.Count, Is.Zero, "Nothing falls apart that was only forgotten.");
        }

        [Test]
        public void ATick_AllocatesNothing()
        {
            // Once around, so everything that is made only once is there.
            Tick(Boulder);
            for (var i = 0; i < 90; i++) Tick();
            _fight.FillPowerOfBoth();
            Tick(TwoStones);

            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 80; i++) Show();
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
            for (var i = 0; i < 80; i++)
            {
                _fight.Tick(default);
                before = GC.GetAllocatedBytesForCurrentThread();
                Show();
                Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
            }
        }

        private int PiecesOfTheFirstHit(CombatEventKind kind, FighterInput marrow)
        {
            Tick(TwoStones, marrow);
            for (var i = 0; i < 100; i++)
            {
                var before = _rubble.Count;
                Tick(FighterButtons.None, marrow);
                if (!_throws.HasHit) continue;

                Assert.That(Happened(kind), Is.True);
                return _rubble.Count - before;
            }

            Assert.Fail("It never hit.");
            return 0;
        }

        private bool Happened(CombatEventKind kind)
        {
            for (var i = 0; i < _fight.Events.Count; i++)
                if (_fight.Events[i].Kind == kind) return true;
            return false;
        }

        private void RunTo(int frame)
        {
            for (var i = 0; Bako.Frame < frame; i++)
            {
                Assert.That(i, Is.LessThan(200));
                Tick();
            }
        }

        private void Tick(FighterButtons buttons = FighterButtons.None, FighterInput marrow = default)
        {
            _fight.Tick(new FighterInput(buttons, buttons & ~FighterButtons.Directions), marrow);
            Show();
        }

        private void Show()
        {
            _dust.Tick(1f);
            _cracks.Tick(1f);
            _rubble.Tick(1f);
            _throws.Tick(_fight, Bako, Bako.Frame, NoHands, Vector3.zero);
            _rubble.Upload();
            _dust.Upload();
            _cracks.Upload(1f);
        }

        /// <summary>Somewhere else at once. The fight keeps where they go next apart from where they are.</summary>
        private static void Put(FighterState side, GroundPosition place)
        {
            Set(side, nameof(FighterState.Position), place);
            Set(side, "Next", place);
        }

        /// <summary>What only the fight itself can do.</summary>
        private static void Set(FighterState side, string property, object value) =>
            typeof(FighterState).GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                .SetValue(side, value);

        private static FighterData Load(string file) =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text);
    }
}
