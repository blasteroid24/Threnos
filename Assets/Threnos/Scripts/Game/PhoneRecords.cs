using System;
using System.Collections.Generic;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The matches of earlier phones of this player that came here in a backup. Each stays under the name of its phone. What is online
    /// under the same name is the same row of matches at another time, so the higher number counts and never both.
    /// </summary>
    internal sealed class PhoneRecords
    {
        private readonly Dictionary<string, MatchRecord> _records = new Dictionary<string, MatchRecord>();

        public IReadOnlyDictionary<string, MatchRecord> All => _records;

        /// <param name="text">From <see cref="ToText"/>.</param>
        public static PhoneRecords From(string text)
        {
            var records = new PhoneRecords();
            var saved = SavedText.Read<Entry>(text);
            if (saved?.phones == null) return records;

            foreach (var phone in saved.phones)
                if (!string.IsNullOrEmpty(phone.device)) records.Raise(phone.device, MatchRecord.From(phone.record));
            return records;
        }

        public string ToText()
        {
            var entry = new Entry { phones = new List<Phone>() };
            foreach (var record in _records) entry.phones.Add(new Phone { device = record.Key, record = record.Value.ToText() });
            return JsonUtility.ToJson(entry);
        }

        public void Raise(string device, MatchRecord record)
        {
            if (!_records.ContainsKey(device)) _records.Add(device, new MatchRecord());
            _records[device].Raise(record);
        }

        /// <summary>The field names are how it is saved, so they stay.</summary>
        [Serializable]
        private sealed class Entry
        {
            public List<Phone> phones;
        }

        [Serializable]
        private sealed class Phone
        {
            public string device;
            public string record;
        }
    }
}
