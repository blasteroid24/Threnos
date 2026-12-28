using System;
using System.Collections.Generic;
using System.Linq;
using Threnos.Combat;
using Threnos.Online;

namespace Threnos.Tests
{
    /// <summary>
    /// Writes down on which tick something was shown, and compares that with what really happened. It knows nothing of how
    /// <see cref="RollbackSide"/> remembers what it has shown.
    /// </summary>
    internal sealed class ShownLog
    {
        /// <summary>One correction moves something by at most that many ticks, and it can be corrected more than once.</summary>
        private const int MostShift = 2 * RollbackSide.MostGuessedTicks;

        private readonly Dictionary<(CombatEventKind, bool, MoveData, int, bool), List<int>> _events =
            new Dictionary<(CombatEventKind, bool, MoveData, int, bool), List<int>>();
        private readonly Dictionary<(int, FighterAction, MoveData, int), List<int>> _frames =
            new Dictionary<(int, FighterAction, MoveData, int), List<int>>();

        public int EventCount => _events.Values.Sum(ticks => ticks.Count);
        public int FrameCount => _frames.Values.Sum(ticks => ticks.Count);

        /// <param name="tick">The one that is shown.</param>
        public void Look(Match match, int tick)
        {
            var fight = match.Fight;
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var what = fight.Events[i];
                Add(_events, (what.Kind, what.By == fight.Fighter, what.Move, what.Index, what.IsByBomb), tick);
            }

            LookAtFrames(fight.Fighter, 1, tick);
            LookAtFrames(fight.Opponent, 2, tick);
        }

        /// <param name="extra">Shown, but it did not happen.</param>
        /// <returns>How many of the things that happened were not shown.</returns>
        public static int CompareEvents(ShownLog shown, ShownLog happened, out int extra) => Compare(shown._events, happened._events, out extra);

        public static int CompareFrames(ShownLog shown, ShownLog happened, out int extra) => Compare(shown._frames, happened._frames, out extra);

        private void LookAtFrames(FighterState side, int number, int tick)
        {
            // The others have no frames that count.
            if (side.Action is FighterAction.Idle or FighterAction.WalkForward or FighterAction.WalkBack or FighterAction.Guard or
                FighterAction.Caught) return;

            for (var frame = Math.Max(0, side.Frame - MostShift); frame <= side.Frame; frame++)
                if (side.JustReached(frame)) Add(_frames, (number, side.Action, side.Move ?? side.HitBy, frame), tick);
        }

        private static int Compare<T>(Dictionary<T, List<int>> shown, Dictionary<T, List<int>> happened, out int extra)
        {
            var (missing, matched) = (0, 0);
            foreach (var (what, ticks) in happened)
            {
                if (!shown.TryGetValue(what, out var times)) times = new List<int>();
                var next = 0;
                foreach (var tick in ticks)
                {
                    // Each one that was shown can stand for one that happened, and only close to it.
                    while (next < times.Count && times[next] < tick - MostShift) next++;
                    if (next < times.Count && times[next] <= tick + MostShift)
                    {
                        next++;
                        matched++;
                    }
                    else missing++;
                }
            }

            extra = shown.Values.Sum(ticks => ticks.Count) - matched;
            return missing;
        }

        private static void Add<T>(Dictionary<T, List<int>> to, T what, int tick)
        {
            if (!to.TryGetValue(what, out var ticks)) to[what] = ticks = new List<int>();
            ticks.Add(tick);
        }
    }
}
