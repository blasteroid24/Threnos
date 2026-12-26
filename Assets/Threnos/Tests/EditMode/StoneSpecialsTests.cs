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
    /// <summary>Bako's prefab with his earth on it: the stone he loses, the arch, and what a reset leaves.</summary>
    public sealed class StoneSpecialsTests
    {
        private const string Prefab = "Assets/Threnos/Prefabs/Bako.prefab";
        private const float FloorOfTheFinisher = 1.62f;
        private static readonly string[] Order = { "StoneShin", "StoneSash", "StoneShoulder", "StoneArm", "StoneHand" };

        private GameObject _bako;
        private StoneSpecials _stone;
        private StoneArm _arm;
        private GameObject[] _parts;
        private GameObject _bareHand;
        private Fight _fight;

        private FighterState Bako => _fight.Fighter;

        [SetUp]
        public void Make()
        {
            _bako = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            _stone = _bako.GetComponent<StoneSpecials>();
            _arm = _bako.GetComponent<StoneArm>();
            var skins = _bako.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(skin => skin.name);
            _parts = Order.Select(part => skins[part].gameObject).ToArray();
            _bareHand = skins["Hand_R"].gameObject;
            _fight = Fight.Duel(Load("bako-thorne"), Load("marrow-quill"));
            // Outside Play Mode nobody else calls it.
            Call("Awake");
            _stone.ResetTo(Bako);
        }

        [TearDown]
        public void Remove()
        {
            Call("OnDestroy");
            Object.DestroyImmediate(_bako);
        }

        [Test]
        public void ThePrefab_HasAllItNeeds()
        {
            var specials = new SerializedObject(_stone);
            foreach (var field in new[]
                     { "_parts", "_leftHand", "_rightHand", "_leftFoot", "_rightFoot", "_rock", "_crack", "_dustPuff" })
                Assert.That(specials.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
            var strikes = specials.FindProperty("_strikes");
            Assert.That(strikes.arraySize, Is.EqualTo(4));
            for (var i = 0; i < strikes.arraySize; i++)
                Assert.That(Bako.Data.FindMove(strikes.GetArrayElementAtIndex(i).FindPropertyRelative("MoveId").stringValue), Is.Not.Null);

            var view = new SerializedObject(_bako.GetComponent<FighterView>());
            Assert.That(view.FindProperty("_stone").objectReferenceValue, Is.SameAs(_stone));
            var finisher = new SerializedObject(view.FindProperty("_finisher").objectReferenceValue);
            Assert.That(finisher.FindProperty("_standOff").floatValue, Is.EqualTo(FloorOfTheFinisher).Within(0.001f), "Room for the arch.");
            Assert.That(ArchPath.StandOff, Is.EqualTo(FloorOfTheFinisher));
        }

        [Test]
        public void ThePartsBreakOffInOrder_AndTheBareHandIsFree()
        {
            for (var lost = 1; lost <= Order.Length; lost++)
            {
                var loose = _stone.LooseCount;
                Lose(lost);
                Show();
                for (var i = 0; i < Order.Length; i++) Assert.That(_parts[i].activeSelf, Is.EqualTo(i >= lost), $"{Order[i]} after {lost}");
                Assert.That(_stone.LooseCount, Is.GreaterThan(loose), "Its blocks fly off.");
                Assert.That(_bareHand.activeSelf, Is.EqualTo(lost == Order.Length));
                Assert.That(_arm.IsWorn, Is.EqualTo(lost < Order.Length));
            }

            Assert.That(_arm.FingerShare, Is.EqualTo(1f));
        }

        [Test]
        public void InPractice_TheStoneGrowsBack_WithinHalfASecond()
        {
            Lose(5);
            Show();
            Lose(0);
            Show();
            Assert.That(_parts.Any(part => part.activeSelf), Is.False, "First it comes out of the floor.");
            Assert.That(_stone.ShownCount, Is.GreaterThan(0));
            for (var tick = 1; tick < 30; tick++) Show();
            Assert.That(_parts.All(part => part.activeSelf), Is.True);
            Assert.That(_bareHand.activeSelf, Is.False);
            Assert.That(_arm.IsWorn, Is.True);
            Assert.That(_stone.ShownCount, Is.Zero);
        }

        [Test]
        public void AReset_ShowsWhatTheFightSays_AtOnce()
        {
            Lose(5);
            Show();
            Lose(0);
            _stone.ResetTo(Bako);
            Assert.That(_parts.All(part => part.activeSelf), Is.True);
            Assert.That(_bareHand.activeSelf, Is.False);
            Assert.That(_stone.LooseCount + _stone.ShownCount + _stone.CrackCount, Is.Zero);

            Lose(2);
            _stone.ResetTo(Bako);
            Assert.That(_parts.Select(part => part.activeSelf), Is.EqualTo(new[] { false, false, true, true, true }));
            Assert.That(_stone.LooseCount, Is.Zero, "Nothing breaks when a round begins.");
        }

        [Test]
        public void HiddenRocks_AreNotThere_WhenHeIsShownAgain()
        {
            _fight.FillPowerOfBoth();
            Tick(FighterButtons.Special | FighterButtons.Down);
            while (Bako.Frame < 12) Tick();
            Assert.That(_stone.ShownCount, Is.EqualTo(2));
            _stone.IsVisible = false;
            Assert.That(_stone.LooseCount + _stone.ShownCount + _stone.CrackCount, Is.Zero);
            Tick();
            Assert.That(_stone.ShownCount, Is.Zero);
        }

        [Test]
        public void TheArch_GrowsStoneByStone_AndNothingStandsAtTheEnd()
        {
            StartTheFinisher();
            var struck = 0;
            var last = 0;
            for (var i = 0; Bako.Action == FighterAction.Finisher; i++)
            {
                Assert.That(i, Is.LessThan(600));
                Tick();
                if (Bako.Action != FighterAction.Finisher) break;
                if (Bako.Frame == last) continue;

                last = Bako.Frame;
                if (_stone.StrikesFar) struck++;
                var stones = last < 18 ? 0 : last < 42 ? 1 : last < 59 ? 2 : last < 72 ? -1 : last < 83 ? 5 : last < 96 ? -1 : last < 141 ? 8 : last < 159 ? 9 : -1;
                if (stones >= 0) Assert.That(_stone.ShownCount, Is.EqualTo(stones), $"Frame {last}");
            }

            Assert.That(struck, Is.EqualTo(5), "Four blows and the keystone.");
            Assert.That(_stone.ShownCount, Is.Zero);
        }

        [Test]
        public void TheArch_StaysWhereItStands_WhenTheKeystoneThrowsThemBack()
        {
            StartTheFinisher();
            var burst = Bako.Data.Finisher.BurstFrame;
            while (Bako.Frame < burst) Tick();
            var stood = NearPillar();
            var distance = _fight.Distance;
            while (Bako.Frame < ArchPath.FallsOn(Bako.Data.Finisher, 1) - 1) Tick();

            Assert.That(_fight.Distance, Is.GreaterThan(distance + 300), "They were thrown back.");
            Assert.That(Vector3.Distance(NearPillar(), stood), Is.LessThan(0.001f));
        }

        [Test]
        public void ATick_AllocatesNothing()
        {
            Lose(5);
            Show();
            Lose(0);
            Show();
            for (var i = 0; i < 40; i++) Show();
            for (var lost = 0; lost <= Order.Length + 1; lost++)
            {
                Lose(lost % (Order.Length + 1));
                var before = GC.GetAllocatedBytesForCurrentThread();
                _stone.Tick(_fight, Bako, Bako.Frame, Vector3.up);
                Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero, $"{lost} lost");
            }
        }

        private void StartTheFinisher()
        {
            _fight = Fight.Duel(Load("bako-thorne"), Load("marrow-quill"));
            while (_fight.Distance > 900) _fight.Tick(new FighterInput(FighterButtons.Forward, FighterButtons.None));
            _fight.FillPowerOfBoth();
            _stone.ResetTo(Bako);
            Tick(FighterButtons.Special);
            for (var i = 0; Bako.Action != FighterAction.Finisher; i++)
            {
                Assert.That(i, Is.LessThan(100));
                Tick();
            }
        }

        private Vector3 NearPillar()
        {
            const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var arch = typeof(StoneSpecials).GetField("_arch", Hidden)!.GetValue(_stone);
            return ((Pose[][])typeof(LastArch).GetField("_poses", Hidden)!.GetValue(arch))[1][0].position;
        }

        private void Tick(FighterButtons buttons = FighterButtons.None)
        {
            _fight.Tick(new FighterInput(buttons, buttons & ~FighterButtons.Directions));
            Show();
        }

        private void Show() => _stone.Tick(_fight, Bako, Bako.Frame, Vector3.up);

        /// <summary>What only the fight itself can do.</summary>
        private void Lose(int parts)
        {
            var each = Bako.Data.Armor.Health / Order.Length;
            typeof(FighterState).GetProperty(nameof(FighterState.ArmorLeft)).SetValue(Bako, (Order.Length - parts) * each);
            Assert.That(Bako.ArmorPartsLost, Is.EqualTo(parts));
        }

        private void Call(string method) =>
            typeof(StoneSpecials).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_stone, null);

        private static FighterData Load(string file) =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text);
    }
}
