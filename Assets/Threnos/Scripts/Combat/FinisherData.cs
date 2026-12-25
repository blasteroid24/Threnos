using System;

namespace Threnos.Combat
{
    /// <summary>
    /// The timing of a finisher after it connects: a run of strikes, a silence, one final burst, and an ending.
    /// Frames count from 1. The burst deals whatever is left of the move's damage.
    /// </summary>
    public sealed class FinisherData
    {
        public FinisherData(int strikes, int strikeDamage, int firstStrike, int strikeGap, int silence, int ending, int slamTicks = 0)
        {
            if (strikes < 1) throw new ArgumentOutOfRangeException(nameof(strikes));
            if (strikeDamage < 0) throw new ArgumentOutOfRangeException(nameof(strikeDamage));
            if (firstStrike < 1) throw new ArgumentOutOfRangeException(nameof(firstStrike));
            if (strikeGap < 1) throw new ArgumentOutOfRangeException(nameof(strikeGap));
            if (silence < 1) throw new ArgumentOutOfRangeException(nameof(silence));
            if (ending < 0) throw new ArgumentOutOfRangeException(nameof(ending));

            if (slamTicks < 0 || slamTicks > ending) throw new ArgumentOutOfRangeException(nameof(slamTicks));

            Strikes = strikes;
            StrikeDamage = strikeDamage;
            FirstStrike = firstStrike;
            StrikeGap = strikeGap;
            Silence = silence;
            Ending = ending;
            SlamTicks = slamTicks;
        }

        public int Strikes { get; }
        public int StrikeDamage { get; }
        public int FirstStrike { get; }
        public int StrikeGap { get; }
        public int Silence { get; }
        public int Ending { get; }

        /// <summary>For a fighter who rides the target down to the floor with the burst: how long that takes. The target is nailed to
        /// the spot and does not slide away. 0: they fall by themselves.</summary>
        public int SlamTicks { get; }

        public int LastStrike => FirstStrike + (Strikes - 1) * StrikeGap;

        public int BurstFrame => LastStrike + Silence;
        public int Total => BurstFrame + Ending;

        /// <summary>The strike that lands on this frame, counted from 0, or -1.</summary>
        public int StrikeAt(int frame)
        {
            if (frame < FirstStrike || frame > LastStrike) return -1;
            return (frame - FirstStrike) % StrikeGap == 0 ? (frame - FirstStrike) / StrikeGap : -1;
        }
    }
}
