using System;

namespace Threnos.Game
{
    /// <summary>How somebody has done with one fighter. The field names are how it is saved, so they stay.</summary>
    [Serializable]
    internal sealed class FighterRecord
    {
        /// <summary>The name of the fighter's file.</summary>
        public string fighter;
        public int echoWins;
        public int echoLosses;
        public int friendWins;
        public int friendLosses;

        public void Add(FighterRecord other)
        {
            echoWins += other.echoWins;
            echoLosses += other.echoLosses;
            friendWins += other.friendWins;
            friendLosses += other.friendLosses;
        }

        /// <summary>To the higher of both numbers, for two states of the same matches.</summary>
        public void Raise(FighterRecord other)
        {
            echoWins = Math.Max(echoWins, other.echoWins);
            echoLosses = Math.Max(echoLosses, other.echoLosses);
            friendWins = Math.Max(friendWins, other.friendWins);
            friendLosses = Math.Max(friendLosses, other.friendLosses);
        }
    }
}
