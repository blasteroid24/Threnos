using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Which drum belongs to which moment of a match.</summary>
    public sealed class RoundSoundsTests
    {
        private const int LongestMatch = 60000;

        private Match _match;
        private List<(RoundCue Cue, int Round)> _heard;

        [SetUp]
        public void SetUp()
        {
            var marrow = FighterFile.Parse(Text("marrow-quill"));
            _match = new Match(marrow, marrow, new OpponentMind(MindFile.Parse(Text("opponent-medium")), 1)) { OpponentRests = true };
            _heard = new List<(RoundCue, int)>();
        }

        [Test]
        public void AMatchLostInTwoRounds_HasTwoStartsAndOneDefeat()
        {
            Play(round => LoseHealth(_match.Fight.Fighter));
            Assert.That(_heard, Is.EqualTo(new[] { (RoundCue.Start, 1), (RoundCue.Start, 2), (RoundCue.Defeat, 2) }));
        }

        [Test]
        public void TheRoundThatDecides_HasADrumOfItsOwn()
        {
            Play(round => LoseHealth(round == 1 ? _match.Fight.Fighter : _match.Fight.Opponent));
            Assert.That(_heard, Is.EqualTo(new[]
            {
                (RoundCue.Start, 1), (RoundCue.Start, 2), (RoundCue.FinalStart, 3), (RoundCue.Victory, 3),
            }));
        }

        [Test]
        public void ARoundThatRunsOutOfTime_SaysSo()
        {
            while (_match.Phase != MatchPhase.RoundOver) Tick();
            Assert.That(_heard, Is.EqualTo(new[] { (RoundCue.Start, 1), (RoundCue.TimeOver, 1) }));
        }

        [Test]
        public void Practice_HasNoRounds_AndNoDrums()
        {
            _match.Restart(asPractice: true);
            for (var i = 0; i < 5000; i++) Tick();
            Assert.That(_heard, Is.Empty);
        }

        /// <param name="end">Ends the round with this number.</param>
        private void Play(System.Action<int> end)
        {
            for (var i = 0; i < LongestMatch && _match.Phase != MatchPhase.MatchOver; i++)
            {
                if (_match.Phase == MatchPhase.Fighting && _match.PhaseTick == 5) end(_match.Round);
                Tick();
            }

            for (var i = 0; i < 100; i++) Tick();
        }

        private void Tick()
        {
            _match.Tick(default);
            var cue = RoundSounds.CueOf(_match);
            if (cue != RoundCue.None) _heard.Add((cue, _match.Round));
        }

        private static void LoseHealth(FighterState side) => typeof(FighterState)
            .GetMethod("LoseHealth", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(side, new object[] { side.Health });

        private static string Text(string file) =>
            AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text;
    }
}
