using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Goes through the versions of each sound in turn. Every sound keeps its own place, so what plays in between
    /// never brings the same version back.</summary>
    internal sealed class SoundVersions
    {
        // Room for every kind of sound, so nothing is allocated during a fight.
        private const int MostSounds = 16;

        private readonly Dictionary<AudioClip[], int> _turns = new(MostSounds);

        public AudioClip Next(AudioClip[] versions)
        {
            _turns.TryGetValue(versions, out var turn);
            _turns[versions] = (turn + 1) % versions.Length;
            return versions[turn];
        }

        /// <summary>Call this when a sound leaves for good, or its versions would stay in the memory.</summary>
        public void Forget(AudioClip[] versions) => _turns.Remove(versions);
    }
}
