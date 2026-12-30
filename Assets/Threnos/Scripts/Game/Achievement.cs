using System;
using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// Something to reach, from achievements.json. It is always counted from the saved matches, never by itself, so that old matches count
    /// too and a new phone knows as much as the old one.
    /// </summary>
    [Serializable]
    internal sealed class Achievement
    {
        /// <summary>Our own name for it. It stays, whatever the achievement is called.</summary>
        [SerializeField] private string key;

        [SerializeField] private string playGames;
        [SerializeField] private string counts;
        [SerializeField] private int steps;

        public string Key => key;

        /// <summary>Its number in Play Console. Empty until it was made there.</summary>
        public string PlayGames => playGames;

        /// <summary>How many it takes. With 1 it is reached at once, and Google wants that kind to be made without steps.</summary>
        public int Steps => steps;

        /// <exception cref="ArgumentException">Something in the file is wrong.</exception>
        public static IReadOnlyList<Achievement> ListFrom(string json)
        {
            var list = JsonUtility.FromJson<Entry>(json)?.achievements;
            if (list == null || list.Count == 0) throw new ArgumentException("The file has no achievements.");

            var keys = new HashSet<string>();
            var ids = new HashSet<string>();
            foreach (var one in list)
            {
                if (string.IsNullOrEmpty(one.key) || !keys.Add(one.key)) throw new ArgumentException($"The achievement \"{one.key}\" has no name of its own.");
                if (one.steps < 1) throw new ArgumentException($"The achievement \"{one.key}\" needs at least one step.");
                if (!string.IsNullOrEmpty(one.playGames) && !ids.Add(one.playGames))
                    throw new ArgumentException($"The achievement \"{one.key}\" has the Play Games number of another one.");
                one.DoneIn(new FighterRecord());
            }

            return list;
        }

        /// <param name="sum">All matches of the player.</param>
        /// <returns>From 0 to <see cref="Steps"/>.</returns>
        public int DoneIn(FighterRecord sum) => Math.Min(steps, counts switch
        {
            "Wins" => sum.echoWins + sum.friendWins,
            "FriendWins" => sum.friendWins,
            _ => throw new ArgumentException($"The achievement \"{key}\" counts \"{counts}\", which nobody knows."),
        });

        [Serializable]
        private sealed class Entry
        {
            public List<Achievement> achievements;
        }
    }
}
