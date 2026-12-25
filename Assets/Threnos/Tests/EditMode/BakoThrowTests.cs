using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Threnos.Tests
{
    /// <summary>Shows Bako's own moves on the real bodies, tick by tick: the grip holds, nobody jumps, and combat and the picture agree on
    /// the floor.</summary>
    public sealed class BakoThrowTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const FighterButtons Palm = FighterButtons.Palm;
        private const FighterButtons Over = FighterButtons.Palm | FighterButtons.Forward;

        /// <summary>Meters in one tick. The slam brings somebody from over his head to the floor with 0.36.</summary>
        private const float FastestBody = 0.4f;

        /// <summary>The most a step may differ from the one before. This is what shows a jump.</summary>
        private const float HardestJolt = 0.16f;

        /// <summary>Meters in one tick for somebody who lies there or gets up.</summary>
        private const float FastestOnTheFloor = 0.1f;

        private static readonly string[] Targets = { "Opponent", "Marrow", "Vesper", "Tamsin", "Isolde", "Bako" };
        private static readonly string[] Files =
            { "marrow-quill", "marrow-quill", "vesper-lune", "tamsin-rook", "isolde-kray", "bako-thorne" };

        private readonly List<GameObject> _figures = new List<GameObject>();
        private Fight _fight;
        private FighterView _bako;
        private FighterView _other;
        private Dictionary<string, Transform> _his;
        private Dictionary<string, Transform> _theirs;

        private FighterState Thrower => _fight.Fighter;
        private FighterState Thrown => _fight.Opponent;

        /// <summary>As near as two bodies get, and a little more.</summary>
        private int Close => Thrower.Data.Movement.BodyRadius + Thrown.Data.Movement.BodyRadius + 20;

        [TearDown]
        public void Remove()
        {
            foreach (var figure in _figures)
            {
                Tell(figure.GetComponent<MarrowBody>(), "OnDestroy");
                Object.DestroyImmediate(figure);
            }

            // Afterimages stand at the top of the scene.
            foreach (var copy in SceneManager.GetActiveScene().GetRootGameObjects().Where(root => root.name == "Afterimage"))
                Object.DestroyImmediate(copy);

            _figures.Clear();
        }

        [Test]
        public void EveryMove_HasItsOwnClip_AsLongAsTheMove()
        {
            SetUp("Marrow");
            var moves = Captured().ToDictionary(captured => captured.MoveId);
            foreach (var move in Thrower.Data.Moves.Where(move => move.Id != "low-kick"))
            {
                Assert.That(moves, Contains.Key(move.Id));
                var clip = moves[move.Id].Clip;
                Assert.That(clip.length * 60f, Is.EqualTo(move.Frames.Total).Within(0.5f), move.Id);
                var grab = moves[move.Id].Grab;
                Assert.That(grab != null, Is.EqualTo(move.Effect == MoveEffect.Grab), move.Id);
                if (grab != null) Assert.That(grab.Miss.length, Is.EqualTo(clip.length).Within(0.001f), move.Id);
            }
        }

        [Test]
        public void EveryMove_HasItsOwnLimb()
        {
            var unknown = PlaceholderPoses.StrikeFor("no such move");
            Assert.That(
                Load("bako-thorne").Moves.Where(move => ReferenceEquals(PlaceholderPoses.StrikeFor(move.Id), unknown))
                    .Select(move => move.Id), Is.Empty);
        }

        [Test]
        public void TheWayOfAThrow_EndsWhereCombatPutsTheTarget()
        {
            SetUp("Marrow");
            foreach (var captured in Captured().Where(captured => captured.Grab != null))
                Assert.That(
                    captured.Grab.End.z, Is.EqualTo(Thrower.Data.FindMove(captured.MoveId).PullTo * GroundSpace.MetersPerUnit).Within(0.01f),
                    captured.MoveId);
        }

        [Test]
        public void AThrow_HoldsOn_AndPutsThemDownWithoutAJump(
            [ValueSource(nameof(Targets))] string target, [Values(Palm, Over)] FighterButtons press)
        {
            SetUp(target);
            Grip(press);
            var before = Middle(_theirs);
            var hisBefore = Middle(_his);
            var landings = 0;
            var ticks = 0;
            var step = 0f;
            while (Thrown.Action == FighterAction.Down)
            {
                Assert.That(ticks++, Is.LessThan(200));
                Tick();
                var now = Middle(_theirs);
                var moved = Vector3.Distance(before, now);
                Assert.That(moved, Is.LessThan(Thrown.Frame > 25 ? FastestOnTheFloor : FastestBody), $"target, frame {Thrown.Frame}");
                // The floor stops them within one tick, and that is meant to be hard.
                if (Thrown.Frame != FallPath.LandTick + 1)
                    Assert.That(Mathf.Abs(moved - step), Is.LessThan(HardestJolt), $"target, frame {Thrown.Frame}");
                step = moved;
                Assert.That(Vector3.Distance(hisBefore, Middle(_his)), Is.LessThan(FastestBody), $"Bako, frame {Thrown.Frame}");
                (before, hisBefore) = (now, Middle(_his));
                if (GrabThrow.LandsNow(_fight, Thrown))
                {
                    landings++;
                    Assert.That(Thrown.Frame, Is.EqualTo(24));
                    Assert.That(Flat(_other.transform.position, GroundSpace.ToWorld(Thrown.Position)), Is.LessThan(0.01f));
                    Assert.That(now.y, Is.LessThan(0.35f), "They lie on the floor.");
                }
            }

            Assert.That(landings, Is.EqualTo(1));
            Assert.That(Flat(_other.transform.position, GroundSpace.ToWorld(Thrown.Position)), Is.LessThan(0.01f));
        }

        [Test]
        public void TheHands_StayOnTheBody_WhileItIsLifted([ValueSource(nameof(Targets))] string target)
        {
            SetUp(target);
            Grip(Palm);
            while (Thrown.Frame < 16)
            {
                Tick();
                if (_fight.HitStop > 0) continue;

                var hands = (_his["Hand.L"].position + _his["Hand.R"].position) / 2f;
                Assert.That(Vector3.Distance(hands, _theirs["Chest"].position), Is.LessThan(0.3f), $"frame {Thrown.Frame}");
            }
        }

        [Test]
        public void OverTheShoulder_HisBodyDoesNotTurnOnTheScreen_WhenCombatTurnsHim()
        {
            SetUp("Marrow");
            Start(Over);
            var turned = 0f;
            var before = _his["Hips"].rotation;
            for (var i = 0; Thrown.Action != FighterAction.Down || Thrown.Frame < 3; i++)
            {
                Assert.That(i, Is.LessThan(60));
                Tick();
                turned = Mathf.Max(turned, Quaternion.Angle(before, _his["Hips"].rotation));
                before = _his["Hips"].rotation;
            }

            Assert.That(turned, Is.LessThan(30f));
            Assert.That(Vector3.Dot(_bako.transform.forward, GroundSpace.ToWorld(Thrower.Aim).normalized), Is.GreaterThan(0.99f));
        }

        [Test]
        public void AtTheEdge_NobodyJumps_AndBothEndWhereCombatHasThem()
        {
            SetUp("Marrow");
            for (var i = 0; i < 300; i++) Tick(FighterButtons.Back);
            for (var i = 0; _fight.Distance > Close; i++)
            {
                Assert.That(i, Is.LessThan(300));
                Tick(default, FighterButtons.Forward);
            }

            Grip(Over);
            var (his, theirs) = (_bako.transform.position, _other.transform.position);
            Assert.That(
                Flat(his, GroundSpace.ToWorld(Thrower.Position)), Is.GreaterThan(0.3f), "Combat takes him away from the edge at once.");
            while (Thrown.Frame < 24)
            {
                Tick();
                Assert.That(Vector3.Distance(his, _bako.transform.position), Is.LessThan(0.15f), $"Bako, frame {Thrown.Frame}");
                Assert.That(Vector3.Distance(theirs, _other.transform.position), Is.LessThan(FastestBody), $"target, frame {Thrown.Frame}");
                (his, theirs) = (_bako.transform.position, _other.transform.position);
            }

            Assert.That(Flat(his, GroundSpace.ToWorld(Thrower.Position)), Is.LessThan(0.001f));
            Assert.That(Flat(theirs, GroundSpace.ToWorld(Thrown.Position)), Is.LessThan(0.01f));
        }

        [Test]
        public void SomebodyWhoIsBeatenByAThrow_LandsOnTheSameTick_AndStaysThere([Values(Palm, Over)] FighterButtons press)
        {
            SetUp("Opponent");
            for (var i = 0; Thrown.Health > 20 && i < 20; i++)
            {
                Grip(Palm);
                while (Thrown.Action == FighterAction.Down) Tick();
                Rest(10);
            }

            Grip(press);
            Assert.That(Thrown.Health, Is.Zero);
            Assert.That(FallPath.LandTickOf(Thrown), Is.EqualTo(24));
            var landings = 0;
            var before = Middle(_theirs);
            for (var i = 0; i < 160; i++)
            {
                Tick();
                if (GrabThrow.LandsNow(_fight, Thrown)) landings++;
                Assert.That(Vector3.Distance(before, Middle(_theirs)), Is.LessThan(FastestBody), $"frame {Thrown.Frame}");
                before = Middle(_theirs);
            }

            Assert.That(landings, Is.EqualTo(1), "Slow motion shows a frame twice, but there is one landing.");
            Assert.That(Thrown.Action, Is.EqualTo(FighterAction.Down));
            Assert.That(before.y, Is.LessThan(0.5f));
        }

        [Test]
        public void AMiss_GoesOnWithTheClipOfAMiss([Values("slam", "over-shoulder")] string id)
        {
            SetUp("Marrow");
            var captured = Captured().Single(move => move.MoveId == id);
            _fight.Tick(new FighterInput(id == "slam" ? Palm : Over, Palm));
            Show();
            for (var i = 1; i < Thrower.Move.Frames.Total; i++)
            {
                Assert.That(ShownClip(_bako), Is.SameAs(captured.Grab.Miss), $"frame {Thrower.Frame}");
                Tick();
            }
        }

        [Test]
        public void AFallAfterAThrow_IsTheSameLengthForBoth_HoweverLateTheGripCame()
        {
            const float grip = 14f / 60f;
            const float land = 22f / 60f;
            const float length = 52f / 60f;
            foreach (var ticksToEnd in new[] { 38, 37, 36 })
            {
                Assert.That(GrabThrow.ThrowerSeconds(0f, ticksToEnd, grip, land, length), Is.EqualTo(grip).Within(0.0001f));
                Assert.That(GrabThrow.ThrowerSeconds(24f, ticksToEnd, grip, land, length), Is.EqualTo(grip + land).Within(0.0001f));
                Assert.That(GrabThrow.ThrowerSeconds(ticksToEnd, ticksToEnd, grip, land, length), Is.EqualTo(length).Within(0.0001f));
            }

            Assert.That(GrabThrow.TargetSeconds(24f, land), Is.EqualTo(land).Within(0.0001f));
            Assert.That(GrabThrow.TargetSeconds(34f, land), Is.EqualTo(land + 10f / 60f).Within(0.0001f));
        }

        [Test]
        public void AThrow_IsNotAThrowOnAChain()
        {
            SetUp("Marrow");
            Grip(Over);
            Assert.That(GrabThrow.Holds(Thrown), Is.True);
            Assert.That(ThrowArc.Carries(Thrown), Is.False);
        }

        [Test]
        public void ShowingAThrow_AllocatesNothing([Values(Palm, Over)] FighterButtons press)
        {
            SetUp("Marrow");
            Grip(press);
            while (Thrown.Action == FighterAction.Down) Tick();
            Rest(20);
            Start(press);
            for (var i = 0; i < 70; i++)
            {
                _fight.Tick(default);
                var before = GC.GetAllocatedBytesForCurrentThread();
                Show();
                Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero, $"tick {i}");
            }
        }

        [Test]
        public void HisAfterimage_HasEveryPartThatIsSeen_AndCostsNoMemory([Values(false, true)] bool isBare)
        {
            SetUp("Marrow");
            var hands = _bako.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            hands.Single(part => part.name == "StoneHand").gameObject.SetActive(!isBare);
            hands.Single(part => part.name == "Hand_R").gameObject.SetActive(isBare);
            var afterimages = _bako.GetComponent<Afterimages>();
            afterimages.Leave();
            var before = GC.GetAllocatedBytesForCurrentThread();
            afterimages.Leave();
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);

            var seen = _bako.GetComponentsInChildren<SkinnedMeshRenderer>().Where(part => part.enabled).ToArray();
            var copy = SceneManager.GetActiveScene().GetRootGameObjects().Where(root => root.name == "Afterimage")
                .Select(root => root.GetComponent<MeshRenderer>()).First(renderer => renderer.enabled);
            Assert.That(copy.sharedMaterials.Length, Is.EqualTo(1));
            Assert.That(
                Triangles(copy.GetComponent<MeshFilter>().sharedMesh), Is.EqualTo(seen.Sum(part => Triangles(part.sharedMesh))));
        }

        [Test]
        public void AStrikeWithoutHisStone_StartsLater_ButDoesNotJump(
            [Values("jab", "boot", "low-sweep")] string id)
        {
            SetUp("Marrow");
            BreakHisStone();
            Assert.That(Thrower.IsBare, Is.True);
            Rest(80);
            var before = Limbs();
            var press = id switch
            {
                "jab" => FighterButtons.Light,
                "boot" => FighterButtons.Heavy,
                _ => FighterButtons.Down | Palm,
            };
            _fight.Tick(new FighterInput(press, press & FighterButtons.Attacks));
            Assert.That(Thrower.Move.Id, Is.EqualTo(id));
            Assert.That(Thrower.Frame, Is.EqualTo(3));
            Show();
            Assert.That(Farthest(before, Limbs()), Is.LessThan(0.16f));
        }

        [Test]
        public void Walking_TheStandingFootStays([Values(false, true)] bool isBare, [Values(false, true)] bool goesBack)
        {
            SetUp("Marrow");
            if (isBare) BreakHisStone();
            Rest(80);
            var slides = new List<float>();
            var feet = new[] { _his["Toes.L"], _his["Toes.R"] };
            for (var i = 0; i < 60; i++) Tick(goesBack ? FighterButtons.Forward : FighterButtons.Back);
            Rest(30);
            for (var i = 0; i < 45 && (goesBack || _fight.Distance > 1000); i++)
            {
                var before = feet.Select(foot => foot.position).ToArray();
                Tick(goesBack ? FighterButtons.Back : FighterButtons.Forward);
                // The foot that stands is the one that moves less.
                if (i >= 14) slides.Add(feet.Select((foot, k) => Flat(foot.position, before[k])).Min());
            }

            slides.Sort();
            Assert.That(slides[slides.Count / 2], Is.LessThan(0.02f), "Meters in one tick, in the middle of all ticks.");
        }

        private void SetUp(string target)
        {
            _fight = Fight.Duel(Load("bako-thorne"), Load(Files[Array.IndexOf(Targets, target)]));
            _bako = Wake("Bako");
            _other = Wake(target);
            _bako.Target = _other;
            _other.Target = _bako;
            _his = Bones(_bako);
            _theirs = Bones(_other);
            _bako.ResetTo(_fight, Thrower);
            _other.ResetTo(_fight, Thrown);
            Rest(20);
        }

        private FighterView Wake(string name)
        {
            var figure = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Threnos/Prefabs/{name}.prefab"));
            _figures.Add(figure);
            var view = figure.GetComponent<FighterView>();
            // Outside Play Mode nobody else calls it. The view needs the others.
            foreach (var part in figure.GetComponentsInChildren<MonoBehaviour>(true))
                if (part != view) Tell(part, "Awake");
            Tell(view, "Awake");
            return view;
        }

        private static void Tell(MonoBehaviour part, string message)
        {
            if (part == null) return;
            part.GetType().GetMethod(message, Hidden)?.Invoke(part, null);
        }

        private void Tick(FighterButtons his = default, FighterButtons theirs = default)
        {
            _fight.Tick(new FighterInput(his, his & FighterButtons.Attacks), new FighterInput(theirs, theirs & FighterButtons.Attacks));
            Show();
        }

        private void Show()
        {
            _bako.ShowTick(_fight, Thrower);
            _other.ShowTick(_fight, Thrown);
        }

        private void Rest(int ticks)
        {
            for (var i = 0; i < ticks; i++) Tick();
        }

        private void Start(FighterButtons press)
        {
            for (var i = 0; _fight.Distance > Close; i++)
            {
                Assert.That(i, Is.LessThan(300));
                Tick(FighterButtons.Forward);
            }

            Tick(press);
        }

        /// <summary>Ends on the tick on which he takes hold.</summary>
        private void Grip(FighterButtons press)
        {
            Start(press);
            for (var i = 0; Thrown.Action != FighterAction.Down; i++)
            {
                Assert.That(i, Is.LessThan(40), "He took hold of nobody.");
                Tick();
            }
        }

        private void BreakHisStone()
        {
            for (var i = 0; !Thrower.IsBare; i++)
            {
                Assert.That(i, Is.LessThan(4000));
                Tick(default, _fight.Distance > 880 ? FighterButtons.Forward : i % 40 == 0 ? FighterButtons.Light : default);
            }
        }

        private IEnumerable<CapturedMove> Captured() =>
            (CapturedMove[])typeof(FighterView).GetField("_captured", Hidden)!.GetValue(_bako);

        private static long Triangles(Mesh mesh) =>
            Enumerable.Range(0, mesh.subMeshCount).Sum(piece => (long)mesh.GetIndexCount(piece)) / 3;

        private static AnimationClip ShownClip(FighterView view) =>
            (AnimationClip)typeof(MarrowBody).GetField("_clip", Hidden)!.GetValue(view.GetComponent<MarrowBody>());

        private static Dictionary<string, Transform> Bones(FighterView view) =>
            view.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(skin => skin.bones).Distinct()
                .GroupBy(bone => bone.name).ToDictionary(bones => bones.Key, bones => bones.First());

        private Vector3[] Limbs() =>
            new[] { "Hand.L", "Hand.R", "Foot.L", "Foot.R", "Head" }.Select(name => _his[name].position).ToArray();

        private static float Farthest(Vector3[] before, Vector3[] now) =>
            before.Select((place, i) => Vector3.Distance(place, now[i])).Max();

        private static Vector3 Middle(Dictionary<string, Transform> bones) => bones["Hips"].position;

        private static float Flat(Vector3 from, Vector3 to) => new Vector2(from.x - to.x, from.z - to.z).magnitude;

        private static FighterData Load(string file) => FighterFile.Parse(
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text);
    }
}
