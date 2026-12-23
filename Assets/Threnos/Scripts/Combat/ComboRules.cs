using System;

namespace Threnos.Combat
{
    /// <summary>What a combo adds to its hits: weight, and an end. The same for every fighter.</summary>
    public static class ComboRules
    {
        /// <summary>Each strike after these takes a little less health.</summary>
        public const int FullDamageHits = 2;
        public const int DamageLossPercent = 10;
        public const int LeastDamagePercent = 50;

        /// <summary>Each hit after these stuns one tick less, down to half.</summary>
        public const int FullStunHits = 5;
        private const int LeastStunShare = 2;

        public const int MostExtraHitStop = 6;

        /// <param name="hitsBefore">Hits this combo has landed already.</param>
        /// <param name="returned">The stored strike it gives back.</param>
        public static int DamageOf(MoveData move, int hitsBefore, int returned = 0)
        {
            // A special is paid for with power, so it always keeps its full worth.
            var full = move.Hit.Damage + returned;
            if (move.IsSpecial) return full;

            var late = Math.Max(0, hitsBefore + 1 - FullDamageHits);
            var percent = Math.Max(LeastDamagePercent, 100 - DamageLossPercent * late);
            return Math.Max(1, full * percent / 100);
        }

        /// <param name="isRepeated">Whether the same move already landed in this combo.</param>
        public static int StunOf(MoveData move, int hitsBefore, bool isRepeated)
        {
            var least = move.Hit.HitStun / LeastStunShare;
            if (isRepeated) return least;
            return Math.Max(least, move.Hit.HitStun - Math.Max(0, hitsBefore + 1 - FullStunHits));
        }

        /// <summary>Each hit of a combo freezes a little longer than it would alone, so the last one is the heaviest.</summary>
        public static int HitStopOf(MoveData move, int hitsBefore) =>
            move.Hit.HitStop + Math.Min(hitsBefore, MostExtraHitStop);
    }
}
