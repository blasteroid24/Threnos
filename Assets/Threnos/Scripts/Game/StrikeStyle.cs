using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>What the common effects of a hit look like on one fighter. It is set on their prefab, so that a new one with other
    /// materials needs no change in <see cref="HitEffects"/>. Untouched it is that of a fighter who throws sparks.</summary>
    [Serializable]
    internal sealed class StrikeStyle
    {
        [SerializeField, Tooltip("Off: specials hit with a plain glint, because the fighter brings splinters or scraps along.")]
        private bool _specialsSpark = true;
        [SerializeField, Tooltip("Off: the same for the hit that starts the finisher.")] private bool _finisherStartSparks = true;
        [SerializeField, Tooltip("Off: the same for its strikes.")] private bool _finisherSparks = true;
        [SerializeField, Tooltip("Off: it does not strike with fist or foot, so nothing draws a streak.")]
        private bool _finisherLeavesStreaks = true;
        [SerializeField, Tooltip("The end of the finisher.")] private LastBlowLook _lastBlow;
        [SerializeField, Tooltip("Clouds of dust at that end.")] private int _lastDust = 5;
        [SerializeField, Tooltip("1 for the dust of a usual fall.")] private float _lastDustSize = 1.5f;
        [SerializeField, Tooltip("Optional. Every hit gives off electricity, drawn with this.")] private Material _electricity;

        public bool SpecialsSpark => _specialsSpark;

        public bool FinisherStartSparks => _finisherStartSparks;

        public bool FinisherSparks => _finisherSparks;

        public bool FinisherLeavesStreaks => _finisherLeavesStreaks;

        public LastBlowLook LastBlow => _lastBlow;

        public int LastDust => _lastDust;

        public float LastDustSize => _lastDustSize;

        public Material Electricity => _electricity;
    }
}
