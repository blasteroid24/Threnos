using System;
using System.Collections.Generic;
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
    /// <summary>Oriel's prefab with her paper on it: the bomb, the blades, the finisher, and what a reset leaves.</summary>
    public sealed class PaperSpecialsTests
    {
        private const string Prefab = "Assets/Threnos/Prefabs/Oriel.prefab";
        private const string Figure = "Assets/Threnos/Prefabs/OrielPaper.prefab";
        private const FighterButtons None = FighterButtons.None;
        private const int Near = 950;
        private const int MostFigureTriangles = 2500;

        private GameObject _oriel;
        private GameObject _marrow;
        private FighterBody _body;
        private PaperSpecials _paper;
        private Fight _fight;

        private FighterState Oriel => _fight.Fighter;

        [SetUp]
        public void Make()
        {
            _oriel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            _paper = _oriel.GetComponent<PaperSpecials>();
            _marrow = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Threnos/Prefabs/Marrow.prefab"));
            _body = _marrow.GetComponentInChildren<FighterBody>();
            _fight = Fight.Duel(Load("oriel-dace"), Load("marrow-quill"));
            while (_fight.Distance > Near) _fight.Tick(new FighterInput(FighterButtons.Forward, None));
            for (var i = 0; i < 30; i++) _fight.Tick(default);
            _fight.FillPowerOfBoth();
            // Outside Play Mode nobody else calls it.
            Call("Awake");
            _paper.ResetTo();
        }

        [TearDown]
        public void Remove()
        {
            Call("OnDestroy");
            Object.DestroyImmediate(_oriel);
            Object.DestroyImmediate(_marrow);
        }

        [Test]
        public void ThePrefab_HasAllItNeeds()
        {
            var field = new SerializedObject(_paper).GetIterator();
            while (field.NextVisible(true))
                if (field.propertyType == SerializedPropertyType.ObjectReference)
                    Assert.That(field.objectReferenceValue, Is.Not.Null, field.propertyPath);

            var view = new SerializedObject(_oriel.GetComponent<FighterView>());
            Assert.That(view.FindProperty("_paper").objectReferenceValue, Is.SameAs(_paper));
            var known = Enumerable.Range(0, view.FindProperty("_captured").arraySize)
                .Select(i => ((CapturedMove)view.FindProperty("_captured").GetArrayElementAtIndex(i).objectReferenceValue).MoveId);
            Assert.That(known, Is.EquivalentTo(Oriel.Data.Moves.Select(move => move.Id)), "Every move has its own clip.");
        }

        [Test]
        public void EveryClip_IsAsLongAsItsMove_AndReachesAsFar()
        {
            foreach (var move in Oriel.Data.Moves.Where(move => move.Id != "low-kick"))
            {
                var file = string.Concat(move.Id.Split('-').Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
                var clip = AssetDatabase.LoadAssetAtPath<CapturedMove>($"Assets/Threnos/Models/Oriel/Moves/{file}.asset");
                Assert.That(clip, Is.Not.Null, file);
                Assert.That(clip.MoveId, Is.EqualTo(move.Id));
                Assert.That(clip.Clip.length * CombatClock.TicksPerSecond, Is.EqualTo(move.Frames.Total).Within(0.6f), move.Id);
                Assert.That(
                    clip.TimeAt(move.Frames, move.Frames.FirstActiveFrame) * CombatClock.TicksPerSecond,
                    Is.EqualTo(move.Frames.FirstActiveFrame).Within(0.6f), move.Id);
            }
        }

        [Test]
        public void AFigure_IsCheap()
        {
            var figure = AssetDatabase.LoadAssetAtPath<GameObject>(Figure);
            var skins = figure.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.That(skins, Has.Length.EqualTo(1));
            Assert.That(skins[0].sharedMesh.triangles.Length / 3, Is.LessThanOrEqualTo(MostFigureTriangles));
            Assert.That(skins[0].sharedMaterials, Has.Length.EqualTo(1));
            Assert.That(skins[0].sharedMaterial.renderQueue, Is.LessThan(2500), "Solid, never see-through.");
            Assert.That(_paper.Figures, Has.Length.EqualTo(5));
        }

        [Test]
        public void TheVictimsClip_LandsWhenCombatPutsThemOnTheFloor()
        {
            var clip = AssetDatabase.LoadAssetAtPath<CapturedFinisher>("Assets/Threnos/Models/Oriel/Moves/Finisher.asset").Victim;
            var finisher = Oriel.Data.Finisher;
            Assert.That(clip.length * CombatClock.TicksPerSecond, Is.EqualTo(finisher.Total).Within(0.6f));
            var rig = _marrow.GetComponentInChildren<Animator>().gameObject;
            float HipsAt(int tick)
            {
                clip.SampleAnimation(rig, tick / (float)CombatClock.TicksPerSecond);
                return _body.JointOf(BodyJoint.Hips).position.y;
            }

            Assert.That(HipsAt(finisher.BurstFrame), Is.GreaterThan(1.2f), "In the packet they hang in the air.");
            Assert.That(HipsAt(finisher.BurstFrame + FallPath.LandTick + 2), Is.LessThan(0.35f));
        }

        [Test]
        public void TheBomb_LeavesHerHand_AndHoldsOnToTheirChest()
        {
            Press(FighterButtons.Palm);
            RunUntil(() => Oriel.Bomb.State == BombState.Flying);
            Assert.That(_paper.Sheets.Shown, Is.GreaterThan(30), "The packet.");
            Assert.That(_paper.Wind.Count, Is.GreaterThan(0));
            RunUntil(() => Oriel.Bomb.State == BombState.Stuck);
            for (var i = 0; i < 6; i++) Tick();
            var chest = _body.JointOf(BodyJoint.Chest);
            Assert.That(Vector3.Distance(_paper.BombPlace, chest.position), Is.LessThan(0.4f));
            Assert.That(
                Vector3.Distance(_paper.BombPlace, _oriel.transform.position + Vector3.up * chest.position.y),
                Is.LessThan(Vector3.Distance(chest.position, _oriel.transform.position + Vector3.up * chest.position.y)), "On her side.");

            RunUntil(() => _paper.Bomb.Swells == 3);
            var scraps = _paper.Sheets.Count;
            RunUntil(() => !Oriel.Bomb.IsOut);
            Assert.That(_paper.Sheets.Count, Is.GreaterThan(scraps + 40));
            for (var i = 0; i < 200; i++) Tick();
            Assert.That(_paper.Sheets.Count + _paper.Sheets.Shown + _paper.Wind.Count, Is.Zero, "Nothing stays.");
        }

        [Test]
        public void ABombThatMeetsNobody_ComesToLieOnTheFloor()
        {
            Press(FighterButtons.Palm);
            RunUntil(() => Oriel.Bomb.State == BombState.Flying);
            foreach (var place in new[] { "Position", "Next" })
                typeof(FighterState).GetProperty(place, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .SetValue(_fight.Opponent, new GroundPosition(0, 3000));
            RunUntil(() => Oriel.Bomb.State == BombState.Lying);
            for (var i = 0; i < 12; i++) Tick();
            Assert.That(_paper.BombPlace.y, Is.InRange(0.05f, 0.25f));
            Assert.That(
                Vector3.Distance(_paper.BombPlace, GroundSpace.ToWorld(Oriel.Bomb.Place) + Vector3.up * _paper.BombPlace.y), Is.LessThan(0.02f));
        }

        [Test]
        public void ADummyWithoutJoints_IsBombedAndWrappedToo()
        {
            _body = null;
            Press(FighterButtons.Palm);
            RunUntil(() => Oriel.Bomb.IsOut);
            RunUntil(() => !Oriel.Bomb.IsOut);
            for (var i = 0; i < 100; i++) Tick();
            _fight.FillPowerOfBoth();
            WalkUp();
            Press(FighterButtons.Special);
            RunUntil(() => Oriel.Action == FighterAction.Finisher && Oriel.Frame == 110);
            Assert.That(_paper.Finale.Wrap.Count, Is.GreaterThan(30));
            Assert.That(_paper.HoldsTarget, Is.False, "Nobody hides a dummy.");
            RunUntil(() => Oriel.Action != FighterAction.Finisher);
        }

        [Test]
        public void ThreeBlades_CutThreeTimes()
        {
            Press(FighterButtons.Special | FighterButtons.Down);
            var cuts = new List<int>();
            for (var i = 0; i < 80; i++)
            {
                Tick();
                if (_paper.StrikesFar) cuts.Add(Oriel.Frame);
            }

            Assert.That(cuts, Is.EqualTo(new[] { 16, 20, 24 }));
        }

        [Test]
        public void TheFinisher_StrikesFiveTimes_WrapsThem_AndHoldsThemUntilTheBurst()
        {
            Press(FighterButtons.Special);
            RunUntil(() => Oriel.Action == FighterAction.Finisher);
            var strikes = new List<int>();
            var gone = new List<int>();
            var held = new List<int>();
            var mostCopies = 0;
            var wrapped = new List<int>();
            while (Oriel.Action == FighterAction.Finisher)
            {
                Tick();
                if (_paper.StrikesFar) strikes.Add(Oriel.Frame);
                if (_paper.IsGone) gone.Add(Oriel.Frame);
                if (_paper.HoldsTarget) held.Add(Oriel.Frame);
                mostCopies = Mathf.Max(mostCopies, _paper.Figures.Count(figure => figure.IsShown));
                if (Oriel.Frame is 40 or 58 or 76 or 94 or 112) wrapped.Add(_paper.Finale.Wrap.Count);
            }

            var burst = Oriel.Data.Finisher.BurstFrame;
            Assert.That(strikes, Is.EqualTo(new[] { 24, 42, 60, 78, 96 }));
            Assert.That(mostCopies, Is.EqualTo(5), "She stands around them five times.");
            Assert.That(wrapped, Is.Ordered);
            Assert.That(wrapped, Is.Unique, "Each copy wraps one more part.");
            Assert.That((gone.First(), gone.Last()), Is.EqualTo((PaperPath.GoneFrame, burst - PaperPath.BackFrom)));
            Assert.That((held.First(), held.Last()), Is.EqualTo((burst - PaperPath.HoldsFrom, burst - 1)));
            Assert.That(_paper.Figures.Any(figure => figure.IsShown), Is.False);
            Assert.That(_paper.IsGone || _paper.HoldsTarget, Is.False);
            Assert.That(_oriel.transform.localScale, Is.EqualTo(Vector3.one));
        }

        [Test]
        public void AResetInTheMiddle_LeavesHerWhole_AndNoPaper()
        {
            Press(FighterButtons.Special);
            RunUntil(() => Oriel.Action == FighterAction.Finisher && Oriel.Frame == 50);
            Assert.That(_paper.IsGone, Is.True);
            _fight.Reset();
            _paper.ResetTo();
            ExpectNoPaper();
        }

        [Test]
        public void HiddenPaper_IsNotThere()
        {
            Press(FighterButtons.Palm);
            RunUntil(() => Oriel.Bomb.IsOut);
            _paper.IsVisible = false;
            ExpectNoPaper();
            Tick();
            ExpectNoPaper();
        }

        [Test]
        public void ATick_AllocatesNothing()
        {
            var sawFinisher = false;
            // Twice: the first time everything is made that is used again and again.
            for (var round = 0; round < 2; round++)
            {
                _fight.Reset();
                while (_fight.Distance > Near) _fight.Tick(new FighterInput(FighterButtons.Forward, None));
                for (var i = 0; i < 26; i++) _fight.Tick(default);
                _fight.FillPowerOfBoth();
                _paper.ResetTo();
                for (var i = 0; i < 560; i++)
                {
                    var press = i switch
                    {
                        0 => FighterButtons.Heavy,
                        44 => FighterButtons.Palm,
                        170 => FighterButtons.Special | FighterButtons.Down,
                        330 => FighterButtons.Special,
                        _ => None,
                    };
                    if (i == 300) _fight.FillPowerOfBoth();
                    var walks = i is > 240 and < 325 && _fight.Distance > Near ? FighterButtons.Forward : None;
                    _fight.Tick(new FighterInput(press | walks, press & FighterButtons.Attacks));
                    sawFinisher |= Oriel.Action == FighterAction.Finisher;
                    var before = GC.GetAllocatedBytesForCurrentThread();
                    _paper.Unfold();
                    _paper.Tick(_fight, Oriel, Oriel.Frame, _body);
                    if (round == 1) Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero, $"tick {i}");
                }
            }

            Assert.That(sawFinisher, Is.True);
        }

        private void ExpectNoPaper()
        {
            Assert.That(_paper.Figures.Any(figure => figure.gameObject.activeSelf), Is.False, "Off, not only out of sight.");
            Assert.That(_paper.Sheets.Count + _paper.Sheets.Shown + _paper.Wind.Count, Is.Zero);
            if (_oriel.activeInHierarchy) Assert.That(_paper.IsGone, Is.False);
        }

        private void WalkUp()
        {
            for (var i = 0; _fight.Distance > Near || Oriel.Action == FighterAction.Attack; i++)
            {
                Assert.That(i, Is.LessThan(400));
                _fight.Tick(new FighterInput(_fight.Distance > Near ? FighterButtons.Forward : None, None));
                Show();
            }

            for (var i = 0; i < 30; i++) Tick();
        }

        private void RunUntil(Func<bool> isSo)
        {
            for (var i = 0; !isSo(); i++)
            {
                Assert.That(i, Is.LessThan(400));
                Tick();
            }
        }

        private void Press(FighterButtons buttons)
        {
            _fight.Tick(new FighterInput(buttons, buttons & FighterButtons.Attacks));
            Show();
        }

        private void Tick()
        {
            _fight.Tick(default);
            Show();
        }

        private void Show()
        {
            _paper.Unfold();
            _oriel.transform.SetPositionAndRotation(
                GroundSpace.ToWorld(Oriel.Position), Quaternion.LookRotation(GroundSpace.ToWorld(Oriel.Aim), Vector3.up));
            var other = _fight.Opponent.Position;
            _marrow.transform.SetPositionAndRotation(
                GroundSpace.ToWorld(other),
                Quaternion.LookRotation(GroundSpace.ToWorld(Oriel.Position) - GroundSpace.ToWorld(other), Vector3.up));
            _paper.Tick(_fight, Oriel, Oriel.Frame, _body);
        }

        private void Call(string method) =>
            typeof(PaperSpecials).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_paper, null);

        private static FighterData Load(string file) =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text);
    }
}
