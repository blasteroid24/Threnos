using System;

namespace Threnos.Combat
{
    /// <summary>What happens when a move connects.</summary>
    public readonly struct MoveHit
    {
        public MoveHit(HitBox box, int damage, int power, int hitStop, int marks)
        {
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage), damage, "Must be 0 or more.");
            if (power < 0) throw new ArgumentOutOfRangeException(nameof(power), power, "Must be 0 or more.");
            if (hitStop < 0) throw new ArgumentOutOfRangeException(nameof(hitStop), hitStop, "Must be 0 or more.");
            if (marks < 0) throw new ArgumentOutOfRangeException(nameof(marks), marks, "Must be 0 or more.");

            Box = box;
            Damage = damage;
            Power = power;
            HitStop = hitStop;
            Marks = marks;
        }

        public HitBox Box { get; }
        public int Damage { get; }

        /// <summary>Power gained.</summary>
        public int Power { get; }

        /// <summary>Ticks both fighters freeze.</summary>
        public int HitStop { get; }

        /// <summary>Marks left on the opponent.</summary>
        public int Marks { get; }
    }
}
