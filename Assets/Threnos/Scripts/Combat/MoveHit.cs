using System;

namespace Threnos.Combat
{
    /// <summary>What happens when a move connects.</summary>
    public readonly struct MoveHit
    {
        public MoveHit(
            HitBox box, int damage, int power, int hitStop, int marks, int hitStun, int blockStun, int pushBack,
            int blockDamage, int knockdown = 0, int launch = 0)
        {
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage), damage, "Must be 0 or more.");
            if (power < 0) throw new ArgumentOutOfRangeException(nameof(power), power, "Must be 0 or more.");
            if (hitStop < 0) throw new ArgumentOutOfRangeException(nameof(hitStop), hitStop, "Must be 0 or more.");
            if (marks < 0) throw new ArgumentOutOfRangeException(nameof(marks), marks, "Must be 0 or more.");
            if (hitStun < 0) throw new ArgumentOutOfRangeException(nameof(hitStun), hitStun, "Must be 0 or more.");
            if (blockStun < 0) throw new ArgumentOutOfRangeException(nameof(blockStun), blockStun, "Must be 0 or more.");
            if (pushBack < 0) throw new ArgumentOutOfRangeException(nameof(pushBack), pushBack, "Must be 0 or more.");
            if (blockDamage < 0 || blockDamage > damage)
                throw new ArgumentOutOfRangeException(nameof(blockDamage), blockDamage, "Must be 0 to the damage.");

            if (knockdown < 0) throw new ArgumentOutOfRangeException(nameof(knockdown), knockdown, "Must be 0 or more.");
            if (launch < 0) throw new ArgumentOutOfRangeException(nameof(launch), launch, "Must be 0 or more.");

            Box = box;
            Damage = damage;
            Power = power;
            HitStop = hitStop;
            Marks = marks;
            HitStun = hitStun;
            BlockStun = blockStun;
            PushBack = pushBack;
            BlockDamage = blockDamage;
            Knockdown = knockdown;
            Launch = launch;
        }

        public HitBox Box { get; }
        public int Damage { get; }

        /// <summary>Power gained. A blocked hit gives half.</summary>
        public int Power { get; }

        /// <summary>Ticks both fighters freeze.</summary>
        public int HitStop { get; }

        /// <summary>Marks left on the opponent.</summary>
        public int Marks { get; }

        /// <summary>Ticks the opponent cannot act after a clean hit. The freeze comes on top.</summary>
        public int HitStun { get; }

        /// <summary>Ticks the opponent has to keep the guard up after blocking.</summary>
        public int BlockStun { get; }

        /// <summary>How far the opponent slides away, in millimeters. A guard halves it, so whoever blocks can hit back.</summary>
        public int PushBack { get; }

        /// <summary>What comes through a guard.</summary>
        public int BlockDamage { get; }

        /// <summary>Ticks until the opponent stands again after a clean hit threw them on the floor. 0 leaves them standing. Nobody can be
        /// hit on the floor, so it also ends a combo.</summary>
        public int Knockdown { get; }

        /// <summary>The speed upward, in millimeters a tick, that a clean hit gives the opponent. In the air they can be hit again.
        /// 0 leaves them on the floor.</summary>
        public int Launch { get; }
    }
}
