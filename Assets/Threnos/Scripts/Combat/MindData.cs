using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>How good the computer opponent is, and what it likes to do. Chances are percentages, times are ticks.</summary>
    public sealed class MindData
    {
        /// <summary>How far back the opponent's memory goes.</summary>
        public const int LongestReaction = 40;

        public MindData(
            string name, int reaction, int reactionSpread, int pause, int pauseSpread, int blockChance, int dodgeChance,
            int punishChance, int comboChance, int specialChance, int finisherChance, int dashChance,
            int warinessPerHit, int mostWariness, int recognizeAfter, int recognizeChance,
            int rowKnownAfter, int rowChance,
            IReadOnlyList<RangeHabits> ranges, IReadOnlyList<AttackString> attacks)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("The opponent needs a name.", nameof(name));
            if (reaction < 1 || reactionSpread < 0 || reaction + reactionSpread > LongestReaction)
                throw new ArgumentOutOfRangeException(nameof(reaction), $"Must be 1 to {LongestReaction} with its spread.");
            if (pause < 1) throw new ArgumentOutOfRangeException(nameof(pause));
            if (pauseSpread < 0) throw new ArgumentOutOfRangeException(nameof(pauseSpread));
            if (warinessPerHit < 0) throw new ArgumentOutOfRangeException(nameof(warinessPerHit));
            if (mostWariness < 0) throw new ArgumentOutOfRangeException(nameof(mostWariness));
            if (recognizeAfter < 1) throw new ArgumentOutOfRangeException(nameof(recognizeAfter));
            if (rowKnownAfter < 1) throw new ArgumentOutOfRangeException(nameof(rowKnownAfter));
            if (blockChance + mostWariness + dodgeChance > 100)
                throw new ArgumentException("Blocking, wariness and dodging together must stay within 100.");
            if (ranges == null || ranges.Count == 0) throw new ArgumentException("The opponent has no habits.");
            if (attacks == null || attacks.Count == 0) throw new ArgumentException("The opponent has no attacks.");
            for (var i = 1; i < ranges.Count; i++)
            {
                if (ranges[i].Farthest <= ranges[i - 1].Farthest)
                    throw new ArgumentException("Ranges must go from near to far.");
            }

            Name = name;
            Reaction = reaction;
            ReactionSpread = reactionSpread;
            Pause = pause;
            PauseSpread = pauseSpread;
            BlockChance = Percent(blockChance, nameof(blockChance));
            DodgeChance = Percent(dodgeChance, nameof(dodgeChance));
            PunishChance = Percent(punishChance, nameof(punishChance));
            ComboChance = Percent(comboChance, nameof(comboChance));
            SpecialChance = Percent(specialChance, nameof(specialChance));
            FinisherChance = Percent(finisherChance, nameof(finisherChance));
            DashChance = Percent(dashChance, nameof(dashChance));
            WarinessPerHit = warinessPerHit;
            MostWariness = mostWariness;
            RecognizeAfter = recognizeAfter;
            RecognizeChance = Percent(recognizeChance, nameof(recognizeChance));
            RowKnownAfter = rowKnownAfter;
            RowChance = Percent(rowChance, nameof(rowChance));
            Ranges = ranges;
            Attacks = attacks;
        }

        public string Name { get; }

        /// <summary>It sees everything the player does this late, as a person would.</summary>
        public int Reaction { get; }
        public int ReactionSpread { get; }

        /// <summary>How long it keeps doing one thing.</summary>
        public int Pause { get; }
        public int PauseSpread { get; }

        /// <summary>For an attack it sees coming. Neither blocking nor dodging it is its mistake.</summary>
        public int BlockChance { get; }
        public int DodgeChance { get; }

        /// <summary>For hitting back while the player recovers.</summary>
        public int PunishChance { get; }

        /// <summary>For each further press of an attack.</summary>
        public int ComboChance { get; }

        /// <summary>For a special after a hit, when there is power for one.</summary>
        public int SpecialChance { get; }

        /// <summary>For that special to be the finisher.</summary>
        public int FinisherChance { get; }

        /// <summary>For covering ground with a dash when it wants to come closer or get away, instead of walking.</summary>
        public int DashChance { get; }

        /// <summary>How much more it blocks and hits back after each combo it takes, so doing the same thing over and over
        /// stops working. Its own hits calm it down again.</summary>
        public int WarinessPerHit { get; }
        public int MostWariness { get; }

        /// <summary>A strike that has caught it this often in a round is one it knows.</summary>
        public int RecognizeAfter { get; }

        /// <summary>For seeing a strike it knows as soon as it ever can, without the spread of its reaction. That only helps
        /// against slow strikes: nothing makes it faster than <see cref="Reaction"/>.</summary>
        public int RecognizeChance { get; }

        /// <summary>A row of strikes seen this often is a habit of the player. Each different one in between takes one off again.</summary>
        public int RowKnownAfter { get; }

        /// <summary>For being ready for that row when the player is near enough to start it.</summary>
        public int RowChance { get; }

        /// <summary>From near to far. The last one also holds beyond its distance.</summary>
        public IReadOnlyList<RangeHabits> Ranges { get; }
        public IReadOnlyList<AttackString> Attacks { get; }

        private static int Percent(int value, string name) =>
            value >= 0 && value <= 100 ? value : throw new ArgumentOutOfRangeException(name, value, "Must be 0 to 100.");
    }
}
