using System;
using System.Linq;
using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Reads how the computer opponent plays from JSON: one file says how good it is, and one for each fighter what it likes to do.
    /// The field names here are the file format.</summary>
    public static class MindFile
    {
        private const char PressSeparator = '+';

        /// <param name="habits">The file of habits of the fighter it plays.</param>
        public static MindData Parse(string json, string habits)
        {
            var file = JsonUtility.FromJson<MindEntry>(json);
            return new MindData(
                file.id, file.reaction, file.reactionSpread, file.pause, file.pauseSpread, file.blockChance,
                file.dodgeChance, file.punishChance, file.comboChance, file.specialChance, file.warinessPerHit,
                file.mostWariness, file.recognizeAfter, file.recognizeChance, file.rowKnownAfter, file.rowChance,
                ParseHabits(habits));
        }

        public static HabitsData ParseHabits(string json)
        {
            var file = JsonUtility.FromJson<HabitsEntry>(json);
            if (file == null || file.ranges == null || file.attacks == null)
                throw new FormatException("A file of habits needs 'ranges' and 'attacks'.");

            return new HabitsData(
                file.fighter, file.dashChance, file.ranges.Select(ToRange).ToArray(), file.attacks.Select(ToAttack).ToArray(),
                ToMoves(file.afterHit), ToMoves(file.whenAttacked));
        }

        private static MoveHabit[] ToMoves(MoveEntry[] entries) => entries == null
            ? Array.Empty<MoveHabit>()
            : entries.Select(entry => new MoveHabit(entry.move, entry.farthest, entry.chance)).ToArray();

        private static RangeHabits ToRange(RangeEntry entry) => new RangeHabits(
            entry.farthest, entry.approach, entry.retreat, entry.sidestep, entry.rest, entry.attack);

        private static AttackString ToAttack(AttackEntry entry)
        {
            // A number that is not in the file is read as 0.
            int? onGuard = entry.weightOnGuard == 0 ? null : entry.weightOnGuard;
            if (!string.IsNullOrEmpty(entry.move))
                return new AttackString(entry.move, entry.farthest, entry.weight, entry.nearest, onGuard);
            if (entry.presses == null)
                throw new FormatException("An attack of the opponent has no 'presses' and no 'move'.");
            return new AttackString(entry.presses.Select(ToPress).ToArray(), entry.farthest, entry.weight, entry.nearest, onGuard);
        }

        /// <summary>One press is written like "Light" or "Down+Heavy".</summary>
        private static FighterButtons ToPress(string text)
        {
            var press = FighterButtons.None;
            foreach (var name in text.Split(PressSeparator))
            {
                if (!Enum.TryParse(name, out FighterButtons button) || !Enum.IsDefined(typeof(FighterButtons), button))
                    throw new FormatException($"'{name}' in '{text}' is not a button.");
                press |= button;
            }

            return press;
        }

        [Serializable]
        private sealed class MindEntry
        {
            public string id;
            public int reaction;
            public int reactionSpread;
            public int pause;
            public int pauseSpread;
            public int blockChance;
            public int dodgeChance;
            public int punishChance;
            public int comboChance;
            public int specialChance;
            public int warinessPerHit;
            public int mostWariness;
            public int recognizeAfter;
            public int recognizeChance;
            public int rowKnownAfter;
            public int rowChance;
        }

        [Serializable]
        private sealed class HabitsEntry
        {
            public string fighter;
            public int dashChance;
            public RangeEntry[] ranges;
            public AttackEntry[] attacks;
            public MoveEntry[] afterHit;
            public MoveEntry[] whenAttacked;
        }

        [Serializable]
        private sealed class RangeEntry
        {
            public int farthest;
            public int approach;
            public int retreat;
            public int sidestep;
            public int rest;
            public int attack;
        }

        [Serializable]
        private sealed class AttackEntry
        {
            public string[] presses;
            public string move;
            public int nearest;
            public int farthest;
            public int weight;
            public int weightOnGuard;
        }

        [Serializable]
        private sealed class MoveEntry
        {
            public string move;
            public int farthest;
            public int chance;
        }
    }
}
