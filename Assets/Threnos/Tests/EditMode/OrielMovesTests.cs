using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Checks that every strike of Oriel's is cut to its frames, that the opponent answers each one in their own way, and that her finisher keeps its own strikes.</summary>
    public sealed class OrielMovesTests
    {
        private const string Moves = "Assets/Threnos/Models/Oriel/Moves/";
        private const string Prefab = "Assets/Threnos/Prefabs/Oriel.prefab";
        private const string Data = "Assets/Threnos/Data/oriel-dace.json";
        private const float Tick = 1f / 60f;
        // The game shows the opponent's reaction on about this tick when the blow lands, so it must still stand in the blow.
        private const float TicksInTheBlow = 3f;

        private static readonly string[] Strikes =
        {
            "QuickHand", "BackHand", "TurningElbow", "HighKick", "WheelKick", "PushKick", "LowKick", "LeapingKick",
            "RisingPalm", "LowSweep",
        };

        [TestCaseSource(nameof(Strikes))]
        public void AStrike_IsAsLongAsItsFrames(string file)
        {
            var strike = Move(file);
            var frames = MoveOf(strike).Frames;
            Assert.That(strike.Clip.length / Tick, Is.EqualTo(frames.Total).Within(0.01f));
            Assert.That(strike.HitTime / Tick, Is.EqualTo(frames.FirstActiveFrame).Within(0.01f));
        }

        [TestCaseSource(nameof(Strikes))]
        public void AStrike_HasAnAnswerOfItsOwn_ThatStandsInTheBlowFirst(string file)
        {
            var strike = Move(file);
            var answer = MoveOf(strike).Hit.Knockdown > 0 ? strike.Thrown : strike.VictimFor(false);
            Assert.That(answer.Clip, Is.Not.Null);
            Assert.That(answer.Peak / Tick, Is.GreaterThan(TicksInTheBlow));
            Assert.That(
                Strikes.Select(Move).Count(other => other.Thrown.Clip == answer.Clip || other.VictimFor(false).Clip == answer.Clip),
                Is.EqualTo(1));
        }

        [Test]
        public void SheFightsWithTheseStrikes()
        {
            var view = new SerializedObject(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab).GetComponent<FighterView>());
            var captured = view.FindProperty("_captured");
            var hers = new List<Object>();
            for (var i = 0; i < captured.arraySize; i++) hers.Add(captured.GetArrayElementAtIndex(i).objectReferenceValue);
            Assert.That(hers, Is.SupersetOf(Strikes.Select(Move)));
        }

        /// <summary>The five copies of the finisher play these assets. Changing a strike of the fight must not change them.</summary>
        [Test]
        public void HerFinisher_KeepsItsOwnStrikes()
        {
            var finisher = new SerializedObject(AssetDatabase.LoadAssetAtPath<ScriptableObject>(Moves + "Finisher.asset"));
            var strikes = finisher.FindProperty("_strikes");
            Assert.That(
                Enumerable.Range(0, strikes.arraySize).Select(i => strikes.GetArrayElementAtIndex(i).objectReferenceValue.name),
                Is.EqualTo(new[] { "FoldsTurningElbow", "FoldsPushKick", "FoldsBackHand", "FoldsLowSweep", "FoldsHighKick" }));
        }

        private static CapturedMove Move(string file) => AssetDatabase.LoadAssetAtPath<CapturedMove>(Moves + file + ".asset");

        private static MoveData MoveOf(CapturedMove strike) =>
            FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(Data).text).FindMove(strike.MoveId);
    }
}
