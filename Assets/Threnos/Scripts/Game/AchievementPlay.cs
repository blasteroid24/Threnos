using System.Collections.Generic;
using System.Threading.Tasks;
using Threnos.Services;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>Tells the device what the player has reached, and opens its page of achievements.</summary>
    internal sealed class AchievementPlay
    {
        private readonly List<Achievement> _atOnce = new List<Achievement>();
        private readonly List<Achievement> _inSteps = new List<Achievement>();
        private readonly IAchievements _device;
        private readonly SavedProgress _progress;
        private readonly Texts _texts;
        private Task<bool> _showing;

        public AchievementPlay(IAchievements device, IReadOnlyList<Achievement> all, SavedProgress progress, Texts texts)
        {
            _device = device;
            _progress = progress;
            _texts = texts;
            foreach (var one in all)
                if (!string.IsNullOrEmpty(one.PlayGames)) (one.Steps == 1 ? _atOnce : _inSteps).Add(one);
        }

        /// <summary>Not while none of them was made at Google, because its page would be empty.</summary>
        public bool AreOffered => _device.AreOffered && _atOnce.Count + _inSteps.Count > 0;

        /// <summary>Why the page did not open, or an empty text.</summary>
        public string Message { get; private set; } = string.Empty;

        /// <summary>Everything that is reached by now. The device may not have listened the last time, so it is always all of it.</summary>
        public void Report()
        {
            if (!AreOffered) return;

            var sum = _progress.Total().Sum();
            var (reached, _) = Begun(_atOnce, sum);
            if (reached.Length > 0) _device.Unlock(reached);
            var (begun, steps) = Begun(_inSteps, sum);
            if (begun.Length > 0) _device.Raise(begun, steps);
        }

        public void Show()
        {
            if (!AreOffered || _showing != null) return;

            Message = string.Empty;
            _showing = _device.ShowAsync();
        }

        /// <summary>Call once per rendered frame.</summary>
        /// <returns>Whether there is a new <see cref="Message"/>.</returns>
        public bool Advance()
        {
            if (_showing is not { IsCompleted: true }) return false;

            var showing = _showing;
            _showing = null;
            if (showing.IsCompletedSuccessfully)
            {
                if (showing.Result) return false;

                Message = _texts["achievements.not-signed-in"];
                return true;
            }

            // The services have logged what they expect to happen now and then. Anything else is a fault in the code.
            var cause = showing.Exception?.InnerException;
            if (cause is not AccountException) Debug.LogException(cause ?? new TaskCanceledException(showing));
            Message = _texts["problem.other"];
            return true;
        }

        private static (string[] Ids, int[] Steps) Begun(List<Achievement> all, FighterRecord sum)
        {
            var ids = new List<string>();
            var steps = new List<int>();
            foreach (var one in all)
            {
                var done = one.DoneIn(sum);
                if (done == 0) continue;

                ids.Add(one.PlayGames);
                steps.Add(done);
            }

            return (ids.ToArray(), steps.ToArray());
        }
    }
}
