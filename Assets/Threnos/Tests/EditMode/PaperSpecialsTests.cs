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
    /// <summary>Oriel's prefab with her paper on it: the decoy, the swap, the blades, the finisher, and what a reset leaves.</summary>
    public sealed class PaperSpecialsTests
    {
        private const string Prefab = "Assets/Threnos/Prefabs/Oriel.prefab";
        private const string Figure = "Assets/Threnos/Prefabs/OrielPaper.prefab";
        private const FighterButtons None = FighterButtons.None;
        private const int Near = 950;
        private const int MostFigureTriangles = 400;

        /// <summary>A ball of paper lies this long at most, with room for a freeze.</summary>
        private const int BallIsGoneAfter = 90;

        private GameObject _oriel;
        private PaperSpecials _paper;
        private Fight _fight;

        private FighterState Oriel => _fight.Fighter;

        [SetUp]
        public void Make()
        {
            _oriel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            _paper = _oriel.GetComponent<PaperSpecials>();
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
        public void TheDecoy_CanShowEveryStrikeSheHas()
        {
            var strikes = new SerializedObject(_paper).FindProperty("_strikes");
            var shown = Enumerable.Range(0, strikes.arraySize)
                .Select(i => ((CapturedMove)strikes.GetArrayElementAtIndex(i).objectReferenceValue).MoveId);
            Assert.That(shown, Is.EquivalentTo(Oriel.Data.Moves.Where(move => move.IsStrike).Select(move => move.Id)));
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
            Assert.That(_paper.Figures, Has.Length.EqualTo(2));
        }

        [Test]
        public void TheDecoy_StandsWhereCombatSays_AndCrumples()
        {
            FoldAfterAKick();
            var figure = _paper.Figures[0];
            Assert.That(figure.IsShown, Is.True);
            Assert.That(
                Vector3.Distance(figure.transform.position, GroundSpace.ToWorld(Oriel.Decoy.Place)), Is.LessThan(0.01f));

            RunUntil(() => !Oriel.Decoy.Stands);
            Assert.That(_paper.Sheets.Count, Is.GreaterThan(0), "Scraps come off it.");
            var last = 0f;
            for (var i = 0; i < 9; i++)
            {
                Tick();
                Assert.That(figure.Crumpled, Is.GreaterThanOrEqualTo(last));
                last = figure.Crumpled;
            }

            for (var i = 0; i < BallIsGoneAfter; i++) Tick();
            Assert.That(figure.IsShown, Is.False);
        }

        [Test]
        public void ATornDecoy_FliesApart()
        {
            _fight.Tick(new FighterInput(FighterButtons.Palm, FighterButtons.Palm));
            Show();
            RunUntil(() => Oriel.Decoy.Stands);
            var scraps = _paper.Sheets.Count;
            var torn = false;
            for (var i = 0; i < 200 && !torn; i++)
            {
                var press = i % 40 == 0 ? FighterButtons.Heavy : None;
                _fight.Tick(default, new FighterInput(FighterButtons.Forward | press, press));
                Show();
                torn = _fight.Events.Any(what => what.Kind == CombatEventKind.DecoyTorn);
            }

            Assert.That(torn, Is.True);
            Assert.That(_paper.Sheets.Count, Is.GreaterThan(scraps + 10));
        }

        [Test]
        public void ASwap_FoldsHerToALine_AndOpensHerAgain()
        {
            FoldAfterAKick();
            RunUntil(() => Oriel.Action == FighterAction.Idle);
            _fight.Tick(new FighterInput(FighterButtons.Palm, FighterButtons.Palm));
            Show();
            Assert.That(Oriel.Move.Effect, Is.EqualTo(MoveEffect.Swap));
            var thinnest = 1f;
            while (Oriel.Action == FighterAction.Attack)
            {
                Tick();
                thinnest = Mathf.Min(thinnest, _oriel.transform.localScale.z);
                Assert.That(_oriel.transform.localScale.y, Is.EqualTo(1f));
            }

            Assert.That(thinnest, Is.LessThan(0.2f));
            Assert.That(_oriel.transform.localScale, Is.EqualTo(Vector3.one));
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
        public void TheFinisher_StrikesFiveTimes_WhileSheIsGone()
        {
            Press(FighterButtons.Special);
            RunUntil(() => Oriel.Action == FighterAction.Finisher);
            var strikes = new List<int>();
            var gone = new List<int>();
            while (Oriel.Action == FighterAction.Finisher)
            {
                Tick();
                if (_paper.StrikesFar) strikes.Add(Oriel.Frame);
                if (_paper.IsGone) gone.Add(Oriel.Frame);
            }

            var finisher = Oriel.Data.Finisher;
            Assert.That(strikes, Is.EqualTo(new[] { 24, 42, 60, 78, 96 }));
            Assert.That(gone.First(), Is.EqualTo(PaperPath.GoneFrame));
            Assert.That(gone.Last(), Is.EqualTo(finisher.BurstFrame - PaperPath.OutBeforeBurst));
            Assert.That(_paper.Figures.Any(figure => figure.IsShown), Is.False);
            Assert.That(_paper.IsGone, Is.False);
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
            FoldAfterAKick();
            _paper.IsVisible = false;
            ExpectNoPaper();
            Tick();
            ExpectNoPaper();
        }

        [Test]
        public void ATick_AllocatesNothing()
        {
            // Twice: the first time everything is made that is used again and again.
            for (var round = 0; round < 2; round++)
            {
                _fight.Reset();
                while (_fight.Distance > Near) _fight.Tick(new FighterInput(FighterButtons.Forward, None));
                for (var i = 0; i < 26; i++) _fight.Tick(default);
                _fight.FillPowerOfBoth();
                _paper.ResetTo();
                for (var i = 0; i < 420; i++)
                {
                    var press = i switch
                    {
                        0 => FighterButtons.Heavy,
                        44 => FighterButtons.Palm,
                        130 => FighterButtons.Special | FighterButtons.Down,
                        _ => None,
                    };
                    _fight.Tick(new FighterInput(press, press & FighterButtons.Attacks));
                    var before = GC.GetAllocatedBytesForCurrentThread();
                    _paper.Unfold();
                    _paper.Tick(_fight, Oriel, Oriel.Frame);
                    if (round == 1) Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero, $"tick {i}");
                }
            }
        }

        private void ExpectNoPaper()
        {
            Assert.That(_paper.Figures.Any(figure => figure.gameObject.activeSelf), Is.False, "Off, not only out of sight.");
            Assert.That(_paper.Sheets.Count + _paper.Sheets.Shown, Is.Zero);
            if (_oriel.activeInHierarchy) Assert.That(_paper.IsGone, Is.False);
        }

        private void FoldAfterAKick()
        {
            Press(FighterButtons.Heavy);
            RunUntil(() => Oriel.Action == FighterAction.Idle);
            Press(FighterButtons.Palm);
            RunUntil(() => Oriel.Decoy.Stands);
            Assert.That(Oriel.Decoy.Copies.Id, Is.EqualTo("high-kick"));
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
            _paper.Tick(_fight, Oriel, Oriel.Frame);
        }

        private void Call(string method) =>
            typeof(PaperSpecials).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_paper, null);

        private static FighterData Load(string file) =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text);
    }
}
