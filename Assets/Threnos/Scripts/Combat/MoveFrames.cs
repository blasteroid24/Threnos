using System;

namespace Threnos.Combat
{
    /// <summary>
    /// The timing of one move, in combat ticks. Frames count from 1, so a move with 9 startup frames
    /// first hits on frame 10.
    /// </summary>
    public readonly struct MoveFrames
    {
        public MoveFrames(int startup, int active, int recovery)
        {
            if (startup < 0) throw new ArgumentOutOfRangeException(nameof(startup), startup, "Must be 0 or more.");
            if (active < 1) throw new ArgumentOutOfRangeException(nameof(active), active, "Must be 1 or more.");
            if (recovery < 0) throw new ArgumentOutOfRangeException(nameof(recovery), recovery, "Must be 0 or more.");

            Startup = startup;
            Active = active;
            Recovery = recovery;
        }

        public int Startup { get; }
        public int Active { get; }
        public int Recovery { get; }

        public int Total => Startup + Active + Recovery;
        public int FirstActiveFrame => Startup + 1;

        public MovePhase PhaseAt(int frame)
        {
            if (frame < 1) throw new ArgumentOutOfRangeException(nameof(frame), frame, "Frames count from 1.");
            if (frame <= Startup) return MovePhase.Startup;
            if (frame <= Startup + Active) return MovePhase.Active;
            return frame <= Total ? MovePhase.Recovery : MovePhase.Finished;
        }
    }
}
