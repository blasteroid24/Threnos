using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>When Oriel's paper folds, swells, opens and moves, and where. Combat only knows when a bomb is out and on which ticks something
    /// strikes.</summary>
    internal static class PaperPath
    {
        /// <summary>A bomb swells so many times before it bursts by itself, evenly over its fuse.</summary>
        public const int Swells = 3;

        /// <summary>In the finisher she folds shut from one of these to the other, and is gone.</summary>
        public const int ShutsFrame = 2;
        public const int GoneFrame = 10;

        /// <summary>A strike's copy comes apart so many ticks after it, and its sheets fly onto the target.</summary>
        public const int CopyStays = 5;

        // All of these are ticks before the burst.
        public const int DrawnInFrom = 52;
        public const int DrawnInBy = 33;
        public const int ClosesFrom = 48;
        public const int ClosedBy = 29;

        /// <summary>From here on nobody could look past the folds, so the target is not drawn.</summary>
        public const int HoldsFrom = 35;
        public const int BackFrom = 38;
        public const int BackBy = 28;
        public const int LeapsAt = 16;

        /// <summary>Ticks before the burst on which the packet cracks.</summary>
        private static readonly int[] Cracks = { 25, 17, 9 };

        /// <summary>Where each copy strikes from, in degrees around the target. 0 is where the finisher began.</summary>
        private static readonly float[] Sides = { 4f, 180f, 28f, 204f, -14f };

        public static int CrackCount => Cracks.Length;

        public static float SideOf(int strike) => Sides[strike % Sides.Length];

        public static int CrackFrame(FinisherData finisher, int crack) => finisher.BurstFrame - Cracks[crack];

        /// <summary>How often a bomb has swollen by now.</summary>
        public static int SwellsOf(PaperBomb bomb, BombData data)
        {
            if (bomb.State is not (BombState.Stuck or BombState.Lying)) return 0;

            var fuse = bomb.State == BombState.Stuck ? data.Fuse : data.FloorFuse;
            return Mathf.Min(Swells, (fuse - bomb.FuseLeft) * (Swells + 1) / fuse);
        }

        /// <summary>How open she herself is in the finisher.</summary>
        public static float OpenInFinisher(FinisherData finisher, float frame) => frame < GoneFrame
            ? 1f - Ramp.Up(frame, ShutsFrame, GoneFrame)
            : Ramp.Up(frame, finisher.BurstFrame - BackFrom, finisher.BurstFrame - BackBy);

        public static bool IsGone(FinisherData finisher, float frame) =>
            frame >= GoneFrame && frame <= finisher.BurstFrame - BackFrom;

        public static bool HoldsTarget(FinisherData finisher, float frame) =>
            frame >= finisher.BurstFrame - HoldsFrom && frame < finisher.BurstFrame;

        /// <summary>From 0 to 1: how far a copy is on its way from her to its own place.</summary>
        public static float CopyArrives(int copy, float frame) => 1f - Mathf.Pow(1f - Mathf.InverseLerp(3f + copy * 1.5f, 15f + copy * 2f, frame), 2.2f);

        public static float CopyOpens(int copy, float frame) => Ramp.Up(frame, 3f + copy * 1.5f, 18f + copy * 2f);
    }
}
