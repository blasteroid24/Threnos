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
    /// <summary>Isolde's plates and lines in her specials, against the real rules.</summary>
    public sealed class ElectricSpecialsTests
    {
        private const int Lines = 64;

        /// <summary>A line on the floor bends this far up at most.</summary>
        private const float Flat = 0.08f;
        private const FighterButtons Down = FighterButtons.Down;
        private const FighterButtons Forward = FighterButtons.Forward;
        private const FighterButtons Special = FighterButtons.Special;

        private GameObject _isolde;
        private MagnetPlates _plates;
        private Arcs _arcs;
        private ArcRings _rings;
        private FloorCracks _cracks;
        private Mesh _mesh;
        private ElectricSpecials _specials;
        private Fight _fight;

        [SetUp]
        public void SetUp()
        {
            _isolde = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Threnos/Prefabs/Isolde.prefab"));
            _plates = _isolde.GetComponent<MagnetPlates>();
            // Outside Play Mode nobody else calls it.
            typeof(MagnetPlates).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_plates, null);
            _arcs = new Arcs(_isolde.transform, null, Lines);
            _mesh = _isolde.transform.Find("Arcs").GetComponent<MeshFilter>().sharedMesh;
            _rings = new ArcRings(_isolde.transform, null, Color.blue);
            _cracks = new FloorCracks(_isolde.transform, null);
            _specials = new ElectricSpecials(_plates, _arcs, _rings, _cracks, Color.blue);
            _fight = Fight.Duel(Load("isolde-kray"), Load("marrow-quill"));
        }

        [TearDown]
        public void Remove()
        {
            Object.DestroyImmediate(_mesh);
            _rings.Dispose();
            _cracks.Dispose();
            Object.DestroyImmediate(_isolde);
        }

        [Test]
        public void Recall_ThePlatesAreThereWhenItHits_AndHomeBeforeItIsOver()
        {
            WalkTo(2100);
            Step(FighterButtons.Palm);
            var move = _fight.Fighter.Move;
            while (_fight.Fighter.Frame < move.Frames.FirstActiveFrame) Step();

            var target = GroundSpace.ToWorld(_fight.Opponent.Position);
            for (var i = 0; i < _plates.Count; i++) Assert.That(OnFloor(_plates.CenterOf(i), target), Is.LessThan(0.8f), $"plate {i}");
            Assert.That(_specials.StrikesFar, Is.True);

            while (_fight.Fighter.Frame < move.Frames.Total - 5) Step();
            Assert.That(_specials.MostOut, Is.LessThan(0.02f));
            while (_fight.Fighter.Action == FighterAction.Attack) Step();
            Assert.That(_specials.StrikesFar, Is.False);
        }

        [Test]
        public void WhenSheIsHit_ThePlatesComeHome()
        {
            WalkTo(900);
            Step(FighterButtons.Palm);
            for (var i = 0; i < 6; i++) Step();
            _fight.Tick(default, new FighterInput(FighterButtons.Light, FighterButtons.Light));
            for (var i = 0; i < 60 && _fight.Fighter.Action != FighterAction.HitStun; i++) Step();
            Assert.That(_fight.Fighter.Action, Is.EqualTo(FighterAction.HitStun));
            Assert.That(_specials.MostOut, Is.GreaterThan(0.1f), "They had not left, so this shows nothing.");
            for (var i = 0; i < 30; i++) Step();
            Assert.That(_specials.MostOut, Is.Zero);
        }

        [Test]
        public void DeadDrop_ThePlatesAreUnderHerBoots_AndTheFloorBreaksWhenSheLands_AndNotBefore()
        {
            WalkTo(1500);
            _fight.FillPower();
            Step(Special | Down);
            var move = _fight.Fighter.Move;
            Assert.That(move.Effect, Is.EqualTo(MoveEffect.DeadDrop));
            while (_fight.Fighter.Frame < move.Frames.FirstActiveFrame) Step();
            for (var i = 0; i < _plates.PerLeg * 2; i++)
                Assert.That(OnFloor(_plates.CenterOf(i), _plates.FootOf(i < _plates.PerLeg)), Is.LessThan(0.2f), $"plate {i}");

            while (_fight.Fighter.Frame < move.Leap.Lands - 1) Step();
            Assert.That(_cracks.Count, Is.Zero, "Too early.");
            Step();
            Assert.That(_cracks.Count, Is.EqualTo(1));
            Assert.That(_rings.Count, Is.EqualTo(2));
            while (_fight.Fighter.Action == FighterAction.Attack) Step();
            Assert.That(_specials.MostOut, Is.LessThan(0.02f));
        }

        [Test]
        public void OnTheFloor_NoLineStandsUp()
        {
            var current = new Current(_plates, _arcs, _rings, _cracks, Color.blue);
            for (var i = 0; i < 20; i++)
            {
                _arcs.Clear();
                current.AlongTheFloor(Vector3.zero, 14, 2.2f, 0.08f, 30);
                _arcs.Upload(1f);
                Assert.That(Drawn().Max(place => place.y), Is.LessThan(Flat));
                Assert.That(Drawn().Min(place => place.y), Is.GreaterThanOrEqualTo(0f));
            }
        }

        [Test]
        public void Railshot_TheRailsStandBesideHerWay_AndStayBehindWhenSheLeaves()
        {
            WalkTo(2400);
            _fight.FillPower();
            Step(Special | Forward);
            var move = _fight.Fighter.Move;
            Assert.That(move.Effect, Is.EqualTo(MoveEffect.Railshot));
            while (_fight.Fighter.Frame < move.Leap.Leaves) Step();
            var start = FloorFrame.Of(_fight.Fighter);
            for (var i = 0; i < _plates.PerLeg * 2; i++)
            {
                var aside = Vector3.Dot(_plates.CenterOf(i) - start.Origin, start.Left);
                Assert.That(aside, Is.EqualTo(i < _plates.PerLeg ? 0.52f : -0.52f).Within(0.03f), $"plate {i}");
            }

            var last = _plates.CenterOf(_plates.PerLeg - 1);
            while (_fight.Fighter.Frame < move.Frames.FirstActiveFrame) Step();
            Assert.That(OnFloor(GroundSpace.ToWorld(_fight.Fighter.Position), start.Origin), Is.GreaterThan(1.4f));
            Assert.That(OnFloor(_plates.CenterOf(_plates.PerLeg - 1), last), Is.LessThan(0.25f));
            while (_fight.Fighter.Action == FighterAction.Attack) Step();
            Assert.That(_specials.MostOut, Is.LessThan(0.02f));
        }

        [Test]
        public void Grounded_IsStillBeforeSheLetsGo_AndTheLightningComesWithTheFloor()
        {
            WalkTo(900);
            _fight.FillPower();
            Step(Special);
            for (var i = 0; i < 60 && _fight.Fighter.Action != FighterAction.Finisher; i++) Step();
            var finisher = _fight.Fighter.Data.Finisher;
            while (_fight.Fighter.Frame < finisher.BurstFrame - 14) Step();
            Assert.That(_specials.IsSilent, Is.True);
            Assert.That(_arcs.Count, Is.Zero);

            while (_fight.Fighter.Frame < finisher.BurstFrame + finisher.SlamTicks - 1) Step();
            Assert.That(_cracks.Count + _rings.Count, Is.Zero, "Too early.");
            Step();
            Assert.That(_fight.Opponent.Frame, Is.EqualTo(FallPath.LandTickOf(_fight.Opponent)));
            var target = GroundSpace.ToWorld(_fight.Opponent.Position);
            var lines = Drawn();
            Assert.That(lines.Max(place => place.y), Is.GreaterThan(5f));
            Assert.That(lines.Any(place => place.y < 0.1f && OnFloor(place, target) < 0.1f), Is.True);
            Assert.That(_cracks.Count, Is.EqualTo(1));
            Assert.That(_rings.Count, Is.EqualTo(3));
        }

        [Test]
        public void Specials_AllocateNothing()
        {
            Play();
            var before = GC.GetAllocatedBytesForCurrentThread();
            Play();
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        private void Play()
        {
            for (var i = 0; i < 4; i++)
            {
                _fight.FillPower();
                Step(i switch
                {
                    0 => FighterButtons.Palm,
                    1 => Special | Down,
                    2 => Special | Forward,
                    _ => Special,
                });
                for (var tick = 0; tick < 320; tick++) Step();
            }
        }

        private Vector3[] Drawn() => _mesh.vertices.Where(place => place != Vector3.zero).ToArray();

        private static float OnFloor(Vector3 from, Vector3 to) => new Vector2(from.x - to.x, from.z - to.z).magnitude;

        private void WalkTo(int distance)
        {
            for (var i = 0; i < 300 && _fight.Distance > distance; i++) Step(Forward);
            for (var i = 0; i < 26; i++) Step();
        }

        private void Step(FighterButtons press = FighterButtons.None)
        {
            _fight.Tick(new FighterInput(press, press & FighterButtons.Attacks));
            var side = _fight.Fighter;
            _isolde.transform.SetPositionAndRotation(
                GroundSpace.ToWorld(side.Position),
                Quaternion.LookRotation(GroundSpace.ToWorld(side.Opponent.Position) - GroundSpace.ToWorld(side.Position)));
            _plates.Tick();
            _arcs.Tick();
            _rings.Tick();
            _cracks.Tick(1f);
            _specials.Tick(_fight, side, side.Frame, null);
            _arcs.Upload(1f);
            _rings.Upload(1f);
            _cracks.Upload(1f);
        }

        private static FighterData Load(string file) => FighterFile.Parse(
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text);
    }
}
