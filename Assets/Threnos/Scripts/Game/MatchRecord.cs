using System;
using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Won and lost matches of every fighter, against the computer and against friends.</summary>
    internal sealed class MatchRecord
    {
        private readonly List<FighterRecord> _fighters;

        public MatchRecord() : this(new List<FighterRecord>())
        {
        }

        private MatchRecord(List<FighterRecord> fighters) => _fighters = fighters;

        public bool IsEmpty => _fighters.Count == 0;

        /// <param name="text">From <see cref="ToText"/>.</param>
        public static MatchRecord From(string text)
        {
            var record = new MatchRecord();
            var saved = SavedText.Read<Entry>(text);
            if (saved?.fighters == null) return record;

            foreach (var fighter in saved.fighters)
                if (!string.IsNullOrEmpty(fighter.fighter)) record.Of(fighter.fighter).Add(fighter);
            return record;
        }

        public string ToText() => JsonUtility.ToJson(new Entry { fighters = _fighters });

        /// <param name="fighter">The name of the fighter's file.</param>
        public void Count(string fighter, bool againstFriend, bool isWon)
        {
            var record = Of(fighter);
            if (againstFriend && isWon) record.friendWins++;
            else if (againstFriend) record.friendLosses++;
            else if (isWon) record.echoWins++;
            else record.echoLosses++;
        }

        public void Add(MatchRecord other)
        {
            foreach (var fighter in other._fighters) Of(fighter.fighter).Add(fighter);
        }

        /// <summary>To the higher of both numbers, for two states of the same matches.</summary>
        public void Raise(MatchRecord other)
        {
            foreach (var fighter in other._fighters) Of(fighter.fighter).Raise(fighter);
        }

        /// <summary>All fighters together.</summary>
        public FighterRecord Sum()
        {
            var sum = new FighterRecord();
            foreach (var fighter in _fighters) sum.Add(fighter);
            return sum;
        }

        /// <summary>Begins with nothing for a fighter who has not fought yet.</summary>
        public FighterRecord Of(string fighter)
        {
            var record = _fighters.Find(one => one.fighter == fighter);
            if (record != null) return record;

            record = new FighterRecord { fighter = fighter };
            _fighters.Add(record);
            return record;
        }

        [Serializable]
        private sealed class Entry
        {
            public List<FighterRecord> fighters;
        }
    }
}
