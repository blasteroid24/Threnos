using System;

namespace Threnos.Combat
{
    /// <summary>What the computer opponent likes to do at one distance. Each number is a weight against the others.</summary>
    public sealed class RangeHabits
    {
        public RangeHabits(int farthest, int approach, int retreat, int sidestep, int rest, int attack)
        {
            if (farthest < 1) throw new ArgumentOutOfRangeException(nameof(farthest));
            if (Math.Min(Math.Min(approach, retreat), Math.Min(sidestep, Math.Min(rest, attack))) < 0)
                throw new ArgumentException("A habit cannot be less than 0.");

            Farthest = farthest;
            Approach = approach;
            Retreat = retreat;
            Sidestep = sidestep;
            Rest = rest;
            Attack = attack;
            if (Total < 1) throw new ArgumentException($"There is nothing to do within {farthest} mm.");
        }

        /// <summary>These habits hold up to this distance, in millimeters.</summary>
        public int Farthest { get; }
        public int Approach { get; }

        /// <summary>Going back is also how it guards.</summary>
        public int Retreat { get; }
        public int Sidestep { get; }
        public int Rest { get; }
        public int Attack { get; }

        public int Total => Approach + Retreat + Sidestep + Rest + Attack;
    }
}
