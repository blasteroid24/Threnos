using System;
using System.Collections.Generic;
using Threnos.Combat;

namespace Threnos.Online
{
    /// <summary>
    /// Makes sure that everything that happens in a match is shown once, however often its ticks are played again. It remembers what was
    /// shown already and lets only the rest through. The same thing a few ticks earlier or later is still the same thing.
    /// Something shown that did not happen after all is only counted: a sound that has begun cannot be taken back.
    /// </summary>
    internal sealed class ShownEvents
    {
        private const int Room = 128;

        /// <summary>A correction moves what happens by at most so many ticks.</summary>
        private const int MostShift = RollbackSide.MostGuessedTicks;

        /// <summary>What happened on the ticks that can still change, as they were played last.</summary>
        private readonly List<Happening> _happened = new List<Happening>(Room);

        /// <summary>Shown, but on a tick that was played again since, and not found there any more so far.</summary>
        private readonly List<Happening> _unconfirmed = new List<Happening>(Room);
        private readonly List<CombatEvent> _new = new List<CombatEvent>(Room);

        /// <summary>How many were shown that never happened.</summary>
        public int False { get; private set; }

        /// <summary>From this tick on, everything is played again.</summary>
        public void GoBackTo(int tick)
        {
            var kept = 0;
            while (kept < _happened.Count && _happened[kept].Tick < tick) kept++;
            for (var i = kept; i < _happened.Count; i++)
                if (_happened[i].IsShown) _unconfirmed.Add(_happened[i]);
            _happened.RemoveRange(kept, _happened.Count - kept);
        }

        public void Record(int tick, IReadOnlyList<CombatEvent> events)
        {
            for (var i = 0; i < events.Count; i++) _happened.Add(new Happening(tick, events[i], isShown: false));
        }

        /// <param name="finalTicks">Ticks before this one can no longer change.</param>
        /// <returns>What has to be shown now. The list is reused.</returns>
        public List<CombatEvent> TakeNew(int finalTicks)
        {
            // Those on the very same tick first, so that of two equal ones each keeps its own.
            for (var i = 0; i < _happened.Count; i++) FindAmongShown(i, 0);
            for (var i = 0; i < _happened.Count; i++) FindAmongShown(i, MostShift);

            _new.Clear();
            for (var i = 0; i < _happened.Count; i++)
            {
                var happening = _happened[i];
                if (happening.IsShown) continue;

                _new.Add(happening.What);
                _happened[i] = happening.AsShown();
            }

            Forget(finalTicks);
            return _new;
        }

        private void FindAmongShown(int index, int mostShift)
        {
            var happening = _happened[index];
            if (happening.IsShown) return;

            var (nearest, shift) = (-1, mostShift + 1);
            for (var i = 0; i < _unconfirmed.Count; i++)
            {
                var away = Math.Abs(_unconfirmed[i].Tick - happening.Tick);
                if (away < shift && IsSame(_unconfirmed[i].What, happening.What)) (nearest, shift) = (i, away);
            }

            if (nearest < 0) return;

            _unconfirmed.RemoveAt(nearest);
            _happened[index] = happening.AsShown();
        }

        private void Forget(int finalTicks)
        {
            var old = 0;
            while (old < _happened.Count && _happened[old].Tick < finalTicks) old++;
            _happened.RemoveRange(0, old);
            for (var i = _unconfirmed.Count - 1; i >= 0; i--)
            {
                // Until then it could still happen a little later.
                if (_unconfirmed[i].Tick + MostShift >= finalTicks) continue;

                _unconfirmed.RemoveAt(i);
                False++;
            }
        }

        /// <summary>The damage and the frame may differ after a correction. It is still one hit.</summary>
        private static bool IsSame(in CombatEvent one, in CombatEvent other) =>
            one.Kind == other.Kind && one.By == other.By && one.Move == other.Move && one.Index == other.Index &&
            one.IsByBomb == other.IsByBomb;

        private readonly struct Happening
        {
            public Happening(int tick, in CombatEvent what, bool isShown)
            {
                Tick = tick;
                What = what;
                IsShown = isShown;
            }

            public int Tick { get; }
            public CombatEvent What { get; }
            public bool IsShown { get; }

            public Happening AsShown() => new Happening(Tick, What, isShown: true);
        }
    }
}
