using System;

namespace Threnos.Online
{
    /// <summary>
    /// Knows which frames of something that runs, a move or a phase of the match, were already shown. Going back can leave out frames,
    /// when the other side started a move a few ticks ago, or repeat them, when a hit turns out to have frozen the fight.
    /// </summary>
    internal sealed class ShownFrames
    {
        private const int MostShift = RollbackSide.MostGuessedTicks;

        /// <summary>More than the ticks that can change, so the start of a run is looked up only while it still can.</summary>
        private const int Memory = 4 * MostShift;

        private readonly Run[] _played = new Run[Memory];

        /// <summary>The last ones that were shown, each with the highest frame shown of it. More than one, because a wrong guess can end a
        /// move on the screen that in truth goes on.</summary>
        private readonly (Run Run, int Highest)[] _shown = new (Run, int)[MostShift];
        private int _oldest;

        /// <param name="kind">Together with <paramref name="what"/>: what runs. Another one, or a lower frame, is a new run.</param>
        public void Record(int tick, int kind, object what, int frame)
        {
            var before = tick == 0 ? default : _played[(tick - 1) % Memory];
            var goesOn = tick > 0 && before.IsLike(kind, what) && frame >= before.Frame;
            _played[tick % Memory] = goesOn
                ? new Run(before.Start, before.FirstFrame, kind, what, frame)
                : new Run(tick, frame, kind, what, frame);
        }

        /// <param name="tick">The one that is shown now.</param>
        /// <returns>How many frames before the current one are new too, or -1 when the current one was shown already.</returns>
        public int Show(int tick)
        {
            var now = _played[tick % Memory];
            var place = PlaceOf(now);
            var highest = now.FirstFrame - 1;
            if (place >= 0)
            {
                highest = _shown[place].Highest;
            }
            else
            {
                place = _oldest;
                _oldest = (_oldest + 1) % _shown.Length;
            }

            _shown[place] = (now, Math.Max(highest, now.Frame));
            return Math.Max(-1, now.Frame - highest - 1);
        }

        /// <returns>Where it is among those that were shown, or -1.</returns>
        private int PlaceOf(in Run run)
        {
            var moved = -1;
            for (var i = 0; i < _shown.Length; i++)
            {
                var shown = _shown[i].Run;
                if (!run.IsLike(shown.Kind, shown.What) || shown.IsNothing) continue;
                if (run.Start == shown.Start) return i;

                // Moved by a correction, unless the one that was shown is still there too. Then this is the next one of its kind.
                if (Math.Abs(run.Start - shown.Start) <= MostShift && !IsStillThere(shown)) moved = i;
            }

            return moved;
        }

        private bool IsStillThere(in Run shown)
        {
            var then = _played[shown.Start % Memory];
            return then.Start == shown.Start && then.IsLike(shown.Kind, shown.What);
        }

        private readonly struct Run
        {
            private readonly bool _isPlayed;

            public Run(int start, int firstFrame, int kind, object what, int frame)
            {
                _isPlayed = true;
                Start = start;
                FirstFrame = firstFrame;
                Kind = kind;
                What = what;
                Frame = frame;
            }

            /// <summary>The tick on which it began.</summary>
            public int Start { get; }
            public int FirstFrame { get; }
            public int Kind { get; }
            public object What { get; }
            public int Frame { get; }

            /// <summary>An empty place.</summary>
            public bool IsNothing => !_isPlayed;

            public bool IsLike(int kind, object what) => Kind == kind && What == what;
        }
    }
}
