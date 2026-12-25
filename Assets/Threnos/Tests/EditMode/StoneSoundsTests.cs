using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace Threnos.Tests
{
    /// <summary>When Bako's stone, his throws and his rocks can be heard. How they sound is for ears.</summary>
    public sealed class StoneSoundsTests
    {
        private const FighterButtons None = FighterButtons.None;
        private const string Audio = "Assets/Threnos/Audio";
        private const int Near = 900;
        private const int Far = 4000;

        private Fight _fight;

        [SetUp]
        public void SetUp() => _fight = Fight.Duel(Load("bako-thorne"), Load("marrow-quill"));

        [Test]
        public void TheScrape_IsHeardBeforeTheHandArrives([Values(Near, Far)] int distance) =>
            Assert.That(CuesAfter(FighterButtons.Palm | FighterButtons.Down, distance), Is.EqualTo(new[] { (5, StoneCue.Scrape) }));

        [Test]
        public void TwoStones_RiseOnTheStamp() =>
            Assert.That(CuesAfter(FighterButtons.Special | FighterButtons.Down, Far), Is.EqualTo(new[] { (9, StoneCue.BlocksRise) }));

        [Test]
        public void TheBoulder_IsPulledFromTheFirstFrame() =>
            Assert.That(CuesAfter(FighterButtons.Special | FighterButtons.Forward, Far), Is.EqualTo(new[] { (1, StoneCue.BoulderPull) }));

        [Test]
        public void TheLastArch_LetsDustFall_ThenTheKeystone_ThenTheArch()
        {
            Assert.That(CuesAfter(FighterButtons.Special, Near), Is.EqualTo(new[]
            {
                (106, StoneCue.Dust), (142, StoneCue.KeystoneFalls), (162, StoneCue.ArchFalls)
            }));

            var rings = Clip("bako-arch-4").length * CombatClock.TicksPerSecond;
            Assert.That(rings, Is.LessThan(_fight.Fighter.Data.Finisher.Silence * 0.6f), "The silence must be heard.");
        }

        [Test]
        public void TheStomp_CracksTheFloor_OnItsFirstActiveFrame()
        {
            WalkTo(Near);
            var cues = new List<(int, StoneCue)>();
            Run(200, tick => tick is 0 or 12 ? FighterButtons.Heavy : None, () => Note(cues));
            Assert.That(cues, Is.EqualTo(new[] { (17, StoneCue.Stomp) }));
        }

        [TestCase("jab", StoneBlow.None)]
        [TestCase("stone-cross", StoneBlow.Hand)]
        [TestCase("headbutt", StoneBlow.None)]
        [TestCase("boot", StoneBlow.Boot)]
        [TestCase("stomp", StoneBlow.Stomp)]
        [TestCase("low-kick", StoneBlow.None)]
        [TestCase("shoulder-charge", StoneBlow.Shoulder)]
        [TestCase("slam", StoneBlow.Grab)]
        [TestCase("over-shoulder", StoneBlow.Grab)]
        [TestCase("low-sweep", StoneBlow.Hand)]
        [TestCase("two-stones", StoneBlow.Block)]
        [TestCase("boulder", StoneBlow.Boulder)]
        [TestCase("last-arch", StoneBlow.None)]
        public void EachMove_SoundsOfWhatItHitsWith(string id, object blow) =>
            Assert.That(StoneSounds.BlowOf(_fight.Fighter, Bako(id)), Is.EqualTo(blow));

        [Test]
        public void OnlyWhatHasASoundOnItsWay_LosesTheWhoosh() =>
            Assert.That(
                _fight.Fighter.Data.Moves.Where(move => StoneSounds.CoversSwing(_fight.Fighter, move)).Select(move => move.Id),
                Is.EquivalentTo(new[] { "low-sweep", "two-stones", "boulder" }));

        [Test]
        public void StoneThatBrokeOff_IsNotHeardAnyMore()
        {
            _fight = Fight.Duel(Load("marrow-quill"), Load("bako-thorne"));
            var bako = _fight.Opponent;
            var cross = bako.Data.Moves.Single(move => move.Id == "stone-cross");
            var charge = bako.Data.Moves.Single(move => move.Id == "shoulder-charge");
            var boot = bako.Data.Moves.Single(move => move.Id == "boot");
            var parts = bako.Data.Armor.Parts;
            for (var i = 0; i < 40 && !bako.IsBare; i++)
            {
                BreakAPart();
                Assert.That(StoneSounds.Covers(bako, charge), Is.EqualTo(bako.ArmorPartsLost <= 2), $"{bako.ArmorPartsLost} parts lost");
                Assert.That(StoneSounds.Covers(bako, cross), Is.EqualTo(bako.ArmorPartsLost < parts), $"{bako.ArmorPartsLost} parts lost");
            }

            Assert.That(bako.IsBare, Is.True);
            Assert.That(StoneSounds.Covers(bako, boot), Is.True);
        }

        [Test]
        public void ABlock_IsHeardPassing_OnceForEachOfThem()
        {
            WalkTo(Far);
            var passes = 0;
            Press(FighterButtons.Special | FighterButtons.Down, () => passes += StoneSounds.HasPassingBlock(_fight.Fighter) ? 1 : 0);
            Assert.That(passes, Is.EqualTo(2));
        }

        [Test]
        public void ABoulder_DoesNotPassLikeABlock()
        {
            WalkTo(Far);
            Press(FighterButtons.Special | FighterButtons.Forward, () => Assert.That(StoneSounds.HasPassingBlock(_fight.Fighter), Is.False));
        }

        [Test]
        public void ARock_BreaksAtTheEdge_OnlyIfItMetNobody()
        {
            Assert.That(BreaksAfter(FighterButtons.Special | FighterButtons.Forward, sidesteps: false), Is.EqualTo(0));
            Assert.That(BreaksAfter(FighterButtons.Special | FighterButtons.Forward, sidesteps: true), Is.EqualTo(1));
        }

        [Test]
        public void ARockThatIsTakenAway_DoesNotBreak()
        {
            WalkTo(Far);
            var ends = new RockEnds();
            _fight.FillPower();
            for (var i = 0; i < 60 && !_fight.Fighter.Rocks.Any(rock => rock.IsFlying); i++)
            {
                _fight.Tick(i == 0 ? Input(FighterButtons.Special | FighterButtons.Forward) : default);
                Assert.That(ends.BreaksNow(_fight, _fight.Fighter), Is.False);
            }

            Assert.That(_fight.Fighter.Rocks.Any(rock => rock.IsFlying), Is.True);
            _fight.Reset();
            for (var i = 0; i < 5; i++)
            {
                Assert.That(ends.BreaksNow(_fight, _fight.Fighter), Is.False);
                _fight.Tick(default);
            }
        }

        [Test]
        public void ARaisedRock_IsHeldUntilItIsThrown()
        {
            Assert.That(HeldAfter(FighterButtons.Special | FighterButtons.Down), Is.EqualTo((9, 36)));
            Assert.That(HeldAfter(FighterButtons.Special | FighterButtons.Forward), Is.EqualTo((1, 32)));
        }

        [TestCase(None, false)]
        [TestCase(FighterButtons.Forward, true)]
        public void AGrab_EndsOnTheFloorOnce_AndOnlyTheOneOverTheShoulderIsHeaved(FighterButtons direction, bool isHeaved)
        {
            WalkTo(Near);
            var heaves = new List<int>();
            var falls = new List<int>();
            Press(FighterButtons.Palm | direction, () =>
            {
                if (StoneSounds.IsHeavedNow(_fight.Opponent)) heaves.Add(_fight.Opponent.Frame);
                if (StoneSounds.IsThrownDownNow(_fight.Opponent)) falls.Add(_fight.Opponent.Frame);
            });
            Assert.That(heaves, Is.EqualTo(isHeaved ? new[] { 1 } : Array.Empty<int>()));
            Assert.That(falls, Is.EqualTo(new[] { FallPath.LandTick }));
        }

        [Test]
        public void AFallAfterAStrike_IsNoThrow()
        {
            WalkTo(Near);
            var hasFallen = false;
            Press(FighterButtons.Palm | FighterButtons.Down, () =>
            {
                hasFallen |= _fight.Opponent.Action == FighterAction.Down;
                Assert.That(StoneSounds.IsThrownDownNow(_fight.Opponent), Is.False);
            });
            Assert.That(hasFallen, Is.True);
        }

        [TestCase("marrow-quill")]
        [TestCase("vesper-lune")]
        [TestCase("tamsin-rook")]
        [TestCase("isolde-kray")]
        public void NobodyElse_SoundsOfStone(string fighter)
        {
            _fight = Fight.Duel(Load(fighter), Load(fighter));
            Assert.That(StoneSounds.HasStone(_fight.Fighter.Data), Is.False);
            Assert.That(_fight.Fighter.Data.Moves.Where(move => StoneSounds.Covers(_fight.Fighter, move)), Is.Empty);
            foreach (var press in new[] { FighterButtons.Special, FighterButtons.Palm | FighterButtons.Down, FighterButtons.Special | FighterButtons.Down })
                Assert.That(CuesAfter(press, Near), Is.Empty);
        }

        /// <summary>The whole component, with every sound in its place, through his moves and the loss of his armor.</summary>
        [Test]
        public void EveryMove_CanBePlayed_AndCostsNoMemory()
        {
            var made = new GameObject("StoneSounds");
            try
            {
                var sounds = Wired(made);
                foreach (var press in new[]
                {
                    FighterButtons.Palm, FighterButtons.Palm | FighterButtons.Forward, FighterButtons.Palm | FighterButtons.Down, FighterButtons.Heavy,
                    FighterButtons.Special | FighterButtons.Down, FighterButtons.Special | FighterButtons.Forward, FighterButtons.Special
                })
                {
                    foreach (var distance in new[] { Near, Far })
                    {
                        WalkTo(distance);
                        Press(press, () => sounds.ShowTick(_fight));
                    }
                }

                _fight = Fight.Duel(Load("marrow-quill"), Load("bako-thorne"));
                for (var i = 0; i < 40 && !_fight.Opponent.IsBare; i++) BreakAPart(() => sounds.ShowTick(_fight));
                Assert.That(_fight.Opponent.IsBare, Is.True);

                _fight = Fight.Duel(Load("bako-thorne"), Load("marrow-quill"));
                _fight.FillPower();
                for (var i = 0; i < 30; i++)
                {
                    _fight.Tick(i == 0 ? Input(FighterButtons.Special | FighterButtons.Down) : default);
                    sounds.ShowTick(_fight);
                }

                Assert.That(() => sounds.ShowTick(_fight), Is.Not.AllocatingGCMemory());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(made);
            }
        }

        [TestCase("Fight")]
        [TestCase("TrainingRoom")]
        public void EverySound_IsInTheScene_AndStopsWithTheOthers(string scene)
        {
            var opened = EditorSceneManager.OpenScene($"Assets/Threnos/Scenes/{scene}.unity", OpenSceneMode.Additive);
            try
            {
                var found = opened.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<StoneSounds>(true)).ToArray();
                Assert.That(found, Has.Length.EqualTo(1), "StoneSounds is not in the scene yet.");
                var used = new List<string>();
                var field = new SerializedObject(found[0]).GetIterator();
                while (field.Next(true))
                {
                    if (field.propertyType != SerializedPropertyType.ObjectReference || !field.propertyPath.StartsWith("_")) continue;

                    Assert.That(field.objectReferenceValue, Is.Not.Null, field.propertyPath);
                    if (field.objectReferenceValue is AudioClip clip) used.Add(clip.name);
                }

                var wired = new SerializedObject(found[0]);
                var pull = (AudioSource)wired.FindProperty("_pullSource").objectReferenceValue;
                Assert.That(pull.playOnAwake, Is.False);
                Assert.That(pull.loop, Is.False);
                Assert.That(pull.spatialBlend, Is.EqualTo(0f));
                used.Add(pull.clip.name);
                Assert.That(used, Is.EquivalentTo(MadeSounds()));

                var common = new SerializedObject(
                    opened.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<FightSounds>(true)).Single());
                Assert.That(common.FindProperty("_stone").objectReferenceValue, Is.SameAs(found[0]));
                Assert.That(
                    wired.FindProperty("_source").objectReferenceValue,
                    Is.SameAs(common.FindProperty("_source").objectReferenceValue), "FightSounds.Hush stops only its own source.");
                Assert.That(pull, Is.Not.SameAs(common.FindProperty("_source").objectReferenceValue));
            }
            finally
            {
                EditorSceneManager.CloseScene(opened, true);
            }
        }

        private static StoneSounds Wired(GameObject made)
        {
            var sounds = made.AddComponent<StoneSounds>();
            var fields = new SerializedObject(sounds);
            fields.FindProperty("_source").objectReferenceValue = made.AddComponent<AudioSource>();
            var pull = made.AddComponent<AudioSource>();
            pull.clip = Clip("bako-boulder-pull");
            fields.FindProperty("_pullSource").objectReferenceValue = pull;
            foreach (var (field, sound) in new[]
            {
                ("_heave", "heave"), ("_slam", "slam"), ("_thrown", "thrown"), ("_lastPart", "last-part"), ("_blocksRise", "blocks-rise"),
                ("_blockPasses", "block-flies"), ("_boulderThrow", "boulder-throw"), ("_boulderHit", "boulder-hit"), ("_dust", "dust"),
                ("_keystoneFalls", "keystone-falls"), ("_keystone", "keystone"), ("_archFalls", "arch-falls")
            }) fields.FindProperty(field).objectReferenceValue = Clip($"bako-{sound}");
            foreach (var (field, sound, count) in new[]
            {
                ("_hand", "hand", 3), ("_guarded", "guard", 2), ("_boot", "boot", 2), ("_stomp", "stomp", 2), ("_shoulder", "charge", 2),
                ("_scrape", "scrape", 2), ("_grab", "grab", 2), ("_part", "part", 3), ("_punched", "punched", 2), ("_blockHit", "block-hit", 2),
                ("_burst", "burst", 2), ("_arch", "arch", 4)
            })
            {
                var list = fields.FindProperty(field);
                list.arraySize = count;
                for (var i = 0; i < count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = Clip($"bako-{sound}-{i + 1}");
            }

            fields.ApplyModifiedPropertiesWithoutUndo();
            return sounds;
        }

        private static IEnumerable<string> MadeSounds() => AssetDatabase.FindAssets("bako- t:AudioClip", new[] { Audio })
            .Select(guid => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)));

        private static FighterData Load(string id) => FighterFile.Parse(
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{id}.json").text);

        private MoveData Bako(string id) => _fight.Fighter.Data.Moves.Single(move => move.Id == id);

        private static AudioClip Clip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Audio}/{name}.wav");
            Assert.That(clip, Is.Not.Null, name);
            return clip;
        }

        private static FighterInput Input(FighterButtons press) => new(press, press & FighterButtons.Attacks);

        /// <summary>From a fresh start.</summary>
        private void WalkTo(int distance)
        {
            _fight.Reset();
            for (var i = 0; i < 200 && _fight.Distance > distance; i++) _fight.Tick(new FighterInput(FighterButtons.Forward, None));
            for (var i = 0; i < 200 && _fight.Distance < distance; i++) _fight.Tick(new FighterInput(FighterButtons.Back, None));
            for (var i = 0; i < 26; i++) _fight.Tick(default);
        }

        private void Note(List<(int, StoneCue)> cues)
        {
            var cue = StoneSounds.CueOf(_fight.Fighter);
            if (cue != StoneCue.None) cues.Add((_fight.Fighter.Frame, cue));
        }

        [Test]
        public void ARockThatIsCaught_DoesNotBreak()
        {
            _fight = Fight.Duel(Load("bako-thorne"), Load("vesper-lune"));
            WalkTo(Far);
            _fight.FillPowerOfBoth();
            var ends = new RockEnds();
            var catches = 0;
            for (var i = 0; i < 200; i++)
            {
                var rock = _fight.Fighter.Rocks[0];
                var isClose = rock.IsFlying && Mathf.Abs(_fight.Distance - FlyingRock.StartAhead - rock.Flown) < 1500;
                var press = FighterButtons.Special | FighterButtons.Down;
                _fight.Tick(
                    i == 0 ? Input(FighterButtons.Special | FighterButtons.Forward) : default,
                    isClose && _fight.Opponent.Action != FighterAction.Attack ? new FighterInput(press, press) : default);
                catches += _fight.Events.Count(combatEvent => combatEvent.Kind == CombatEventKind.HitCaught);
                Assert.That(ends.BreaksNow(_fight, _fight.Fighter), Is.False);
            }

            Assert.That(catches, Is.EqualTo(1));
        }

        /// <summary>Presses once with full power, and lists what can be heard until the move is over, with its frame.</summary>
        private List<(int, StoneCue)> CuesAfter(FighterButtons press, int distance)
        {
            WalkTo(distance);
            var cues = new List<(int, StoneCue)>();
            Press(press, () => Note(cues));
            return cues;
        }

        /// <summary>The first and the last frame on which a raised rock waits.</summary>
        private (int, int) HeldAfter(FighterButtons press)
        {
            WalkTo(Far);
            var held = new List<int>();
            Press(press, () =>
            {
                if (StoneSounds.HoldsRock(_fight.Fighter)) held.Add(_fight.Fighter.Frame);
            });
            return (held.First(), held.Last());
        }

        private int BreaksAfter(FighterButtons press, bool sidesteps)
        {
            WalkTo(Far);
            _fight.FillPower();
            var ends = new RockEnds();
            var breaks = 0;
            for (var i = 0; i < 200; i++)
            {
                var step = sidesteps && i is 34 or 52 ? new FighterInput(FighterButtons.SidestepLeft, FighterButtons.SidestepLeft) : default;
                _fight.Tick(i == 0 ? Input(press) : default, step);
                if (ends.BreaksNow(_fight, _fight.Fighter)) breaks++;
            }

            return breaks;
        }

        private void BreakAPart(Action onEachTick = null)
        {
            WalkToOpponent();
            var lost = _fight.Opponent.ArmorPartsLost;
            for (var i = 0; i < 400 && _fight.Opponent.ArmorPartsLost == lost; i++)
            {
                _fight.Tick(i % 60 == 0 ? Input(FighterButtons.Heavy) : default);
                onEachTick?.Invoke();
            }

            for (var i = 0; i < 90; i++)
            {
                _fight.Tick(default);
                onEachTick?.Invoke();
            }
        }

        private void WalkToOpponent()
        {
            for (var i = 0; i < 200 && _fight.Distance > 1000; i++) _fight.Tick(new FighterInput(FighterButtons.Forward, None));
        }

        private void Press(FighterButtons press, Action onEachStep)
        {
            _fight.FillPower();
            Run(400, tick => tick == 0 ? press : None, onEachStep);
        }

        private void Run(int ticks, Func<int, FighterButtons> press, Action onEachStep)
        {
            for (var i = 0; i < ticks; i++)
            {
                _fight.Tick(Input(press(i)));
                if (_fight.HasAdvanced) onEachStep();
            }
        }
    }
}
