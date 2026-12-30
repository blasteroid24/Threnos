using System.Linq;
using System.Threading.Tasks;
using Threnos.Services;

namespace Threnos.Tests
{
    /// <summary>Stands in for Google Play Games, and remembers what it was told.</summary>
    internal sealed class MadeUpAchievements : IAchievements
    {
        /// <summary>Those of the game, as if they had been made in Play Console.</summary>
        public const string File = "{ \"achievements\": [" +
            "{ \"key\": \"first-win\", \"playGames\": \"FIRST\", \"counts\": \"Wins\", \"steps\": 1 }," +
            "{ \"key\": \"ten-wins\", \"playGames\": \"TEN\", \"counts\": \"Wins\", \"steps\": 10 }," +
            "{ \"key\": \"friend-win\", \"playGames\": \"FRIEND\", \"counts\": \"FriendWins\", \"steps\": 1 }] }";

        public bool AreOffered { get; set; } = true;

        /// <summary>The words of the last time, or an empty text.</summary>
        public string Unlocked { get; private set; } = string.Empty;

        public string Raised { get; private set; } = string.Empty;

        public int Calls { get; private set; }

        /// <summary>What happens when the page is asked for.</summary>
        public Task<bool> Page { get; set; } = Task.FromResult(true);

        public int Shows { get; private set; }

        public void Unlock(string[] ids)
        {
            Calls++;
            Unlocked = string.Join(" ", ids);
        }

        public void Raise(string[] ids, int[] steps)
        {
            Calls++;
            Raised = string.Join(" ", ids.Zip(steps, (id, step) => $"{id}:{step}"));
        }

        public Task<bool> ShowAsync()
        {
            Shows++;
            return Page;
        }
    }
}
