using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>These kicks were recorded for much more time than combat gives them, and looked like a film that runs too fast.</summary>
    public sealed class KickClipTests
    {
        /// <summary>Of the speed the clip was made for. A startup ends a quarter faster on purpose.</summary>
        private const float Fastest = 1.3f;

        /// <summary>The first tick of the way back also ends the hit.</summary>
        private const float FastestAfterTheHit = 2f;

        [TestCase("Marrow", "marrow-quill", "TailKick")]
        [TestCase("Marrow", "marrow-quill", "HurricaneKick")]
        [TestCase("Marrow", "marrow-quill", "FlyingKick")]
        [TestCase("Vesper", "vesper-lune", "LungingKick")]
        public void AKick_IsNeverPlayedTooFast(string who, string file, string kick)
        {
            var captured = AssetDatabase.LoadAssetAtPath<CapturedMove>($"Assets/Threnos/Models/{who}/Moves/{kick}.asset");
            var fighter = FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Threnos/Data/{file}.json").text);
            var frames = fighter.Moves.Single(move => move.Id == captured.MoveId).Frames;
            for (var frame = 1; frame <= frames.Total; frame++)
            {
                var before = frame == 1 ? 0f : captured.TimeAt(frames, frame - 1);
                var speed = (captured.TimeAt(frames, frame) - before) * CombatClock.TicksPerSecond;
                var isAfterTheHit = frame == frames.Startup + frames.Active + 1;
                Assert.That(speed, Is.LessThan(isAfterTheHit ? FastestAfterTheHit : Fastest), $"frame {frame}");
            }
        }
    }
}
