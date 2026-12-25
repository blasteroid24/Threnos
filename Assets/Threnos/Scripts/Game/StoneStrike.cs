using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>A strike that is heavy enough to break stone or the floor.</summary>
    [Serializable]
    internal struct StoneStrike
    {
        public string MoveId;
        [Tooltip("Splinters where it lands.")] public int Grit;
        [Tooltip("Meters across, of the dust where it lands.")] public float Dust;
        [Tooltip("Meters across, of the cracks in the floor under his foot. 0 for none.")] public float Crack;
        [Tooltip("The part of his stone that strikes, counted from 0 in the order they break off. -1 for a bare foot.")]
        public int Part;
    }
}
