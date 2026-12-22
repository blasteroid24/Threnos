using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>Checks that sounds are ready before they are needed. Otherwise the first of each comes late.</summary>
    public sealed class SoundImportTests
    {
        private static IEnumerable<string> Sounds() =>
            AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Threnos/Audio" })
                .Select(AssetDatabase.GUIDToAssetPath);

        [TestCaseSource(nameof(Sounds))]
        public void Sound_IsLoadedAndDecodedAhead(string path)
        {
            var settings = ((AudioImporter)AssetImporter.GetAtPath(path)).defaultSampleSettings;

            Assert.That(settings.preloadAudioData, Is.True);
            Assert.That(settings.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
        }
    }
}
