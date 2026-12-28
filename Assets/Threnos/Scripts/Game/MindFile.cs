using System;
using System.Linq;
using Threnos.Combat;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Reads how the computer opponent plays from JSON. The field names here are the file format.</summary>
    public static class MindFile
    {
        private const char PressSeparator = '+';

        public static MindData Parse(string json)
        {
            var file = JsonUtility.FromJson<MindEntry>(json);
            if (file == null || file.ranges == null || file.attacks == null)
                throw new FormatException("The opponent file needs 'ranges' and 'attacks'.");

            return new MindData(
                file.name, file.reaction, file.reactionSpread, file.pause, file.pauseSpread, file.blockChance,
                file.dodgeChance, file.punishChance, file.comboChance, file.specialChance, file.finisherChance,
                file.dashChance, file.warinessPerHit, file.mostWariness, file.recognizeAfter,
                file.recognizeChance, file.rowKnownAfter, file.rowChance, file.ranges.Select(ToRange).ToArray(),
                file.attacks.Select(ToAttack).ToArray());
        }

        private static RangeHabits ToRange(RangeEntry entry) => new RangeHabits(
            entry.farthest, entry.approach, entry.retreat, entry.sidestep, entry.rest, entry.attack);

        private static AttackString ToAttack(AttackEntry entry)
        {
            if (!string.IsNullOrEmpty(entry.special))
                return new AttackString(entry.special, entry.farthest, entry.weight);
            if (entry.presses == null)
                throw new FormatException("An attack of the opponent has no 'presses' and no 'special'.");
            return new AttackString(entry.presses.Select(ToPress).ToArray(), entry.farthest, entry.weight);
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
            public string name;
            public int reaction;
            public int reactionSpread;
            public int pause;
            public int pauseSpread;
            public int blockChance;
            public int dodgeChance;
            public int punishChance;
            public int comboChance;
            public int specialChance;
            public int finisherChance;
            public int dashChance;
            public int warinessPerHit;
            public int mostWariness;
            public int recognizeAfter;
            public int recognizeChance;
            public int rowKnownAfter;
            public int rowChance;
            public RangeEntry[] ranges;
            public AttackEntry[] attacks;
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
            public string special;
            public int farthest;
            public int weight;
        }
    }
}
