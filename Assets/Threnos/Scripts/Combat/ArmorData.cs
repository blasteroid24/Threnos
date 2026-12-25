using System;

namespace Threnos.Combat
{
    /// <summary>For a fighter in stone. It takes a share of every clean hit until it is used up, and breaks off part by part. Each lost
    /// part makes the fighter faster.</summary>
    public sealed class ArmorData
    {
        public ArmorData(int parts, int partHealth, int damageShare, int pushShare, int speedPerPart, int bareHeadStart)
        {
            if (parts < 1) throw new ArgumentOutOfRangeException(nameof(parts), parts, "Must be 1 or more.");
            if (partHealth < 1) throw new ArgumentOutOfRangeException(nameof(partHealth), partHealth, "Must be 1 or more.");
            if (damageShare < 2) throw new ArgumentOutOfRangeException(nameof(damageShare), damageShare, "Must be 2 or more.");
            if (pushShare < 1) throw new ArgumentOutOfRangeException(nameof(pushShare), pushShare, "Must be 1 or more.");
            if (speedPerPart < 0) throw new ArgumentOutOfRangeException(nameof(speedPerPart), speedPerPart, "Must be 0 or more.");
            if (bareHeadStart < 0) throw new ArgumentOutOfRangeException(nameof(bareHeadStart), bareHeadStart, "Must be 0 or more.");

            Parts = parts;
            PartHealth = partHealth;
            DamageShare = damageShare;
            PushShare = pushShare;
            SpeedPerPart = speedPerPart;
            BareHeadStart = bareHeadStart;
        }

        public int Parts { get; }

        /// <summary>The damage one part takes before it breaks off.</summary>
        public int PartHealth { get; }

        /// <summary>The stone takes one part in this many of each clean hit.</summary>
        public int DamageShare { get; }

        /// <summary>While any stone is left, hits push this many times less.</summary>
        public int PushShare { get; }

        /// <summary>What each lost part adds to walking and dashing, in millimeters a tick.</summary>
        public int SpeedPerPart { get; }

        /// <summary>With no stone left, strikes skip this many startup frames. Grabs and specials do not.</summary>
        public int BareHeadStart { get; }

        public int Health => Parts * PartHealth;
    }
}
