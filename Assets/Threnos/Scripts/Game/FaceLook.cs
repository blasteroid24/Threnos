using System;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>One expression. Each part goes from 0, at rest, to 1.</summary>
    [Serializable]
    internal struct FaceLook
    {
        [Range(0f, 1f), Tooltip("Eyelids closed.")] public float Shut;
        [Range(0f, 1f), Tooltip("Brows drawn down and together.")] public float Brow;
        [Range(0f, 1f), Tooltip("Eyes narrow, cheeks up, teeth clenched.")] public float Effort;
        [Range(0f, 1f), Tooltip("Mouth open.")] public float Mouth;

        public static FaceLook Lerp(in FaceLook from, in FaceLook to, float amount) => new FaceLook
        {
            Shut = Mathf.Lerp(from.Shut, to.Shut, amount),
            Brow = Mathf.Lerp(from.Brow, to.Brow, amount),
            Effort = Mathf.Lerp(from.Effort, to.Effort, amount),
            Mouth = Mathf.Lerp(from.Mouth, to.Mouth, amount),
        };
    }
}
