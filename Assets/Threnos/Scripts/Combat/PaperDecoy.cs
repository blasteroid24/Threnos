namespace Threnos.Combat
{
    /// <summary>
    /// A paper figure on the spot where its fighter folded it. It waits, then turns to the opponent once and repeats the last strike
    /// its fighter started before folding. Each fighter who can fold has one that is used again and again.
    /// </summary>
    public sealed class PaperDecoy
    {
        private readonly DecoyData _data;

        internal PaperDecoy(DecoyData data) => _data = data;

        public bool Stands { get; private set; }

        /// <summary>The strike it repeats, or null: then it only stands there. Stays readable after it is gone.</summary>
        public MoveData Copies { get; private set; }

        public GroundPosition Place { get; internal set; }

        /// <summary>The line it strikes along. Until then, the way its fighter looked when folding it.</summary>
        public GroundPosition Aim { get; private set; }

        /// <summary>Ticks since it was folded, counted from 1.</summary>
        public int Clock { get; private set; }

        /// <summary>Ticks until the next one can be folded.</summary>
        public int RestLeft { get; private set; }

        /// <summary>The frame of its strike, counted from 1. 0 while it waits.</summary>
        public int StrikeFrame => Stands && Clock > _data.Wait ? Clock - _data.Wait : 0;

        public bool IsStriking => StrikeFrame > 0 && Copies != null;

        /// <summary>Whether it already shows that its strike is about to come.</summary>
        public bool Warns => Stands && Copies != null && StrikeFrame == 0 && Clock > _data.Wait - _data.Warning;

        internal bool CanBeFolded => !Stands && RestLeft == 0;

        /// <summary>Whether its strike is on its way or meets somebody now.</summary>
        internal bool IsDangerous =>
            IsStriking && Copies.Frames.PhaseAt(StrikeFrame) is MovePhase.Startup or MovePhase.Active;

        /// <summary>Whether a swap that starts now is done before it begins to strike.</summary>
        internal bool HasTimeFor(MoveData swap) => Stands && Clock + swap.Frames.Startup <= _data.Wait;

        internal void Fold(GroundPosition place, GroundPosition aim, MoveData copies)
        {
            Stands = true;
            Place = place;
            Aim = aim;
            Copies = copies;
            Clock = 1;
        }

        /// <summary>Its next tick: standing, stepping into the strike, or the rest after it.</summary>
        /// <returns>Whether its work is done, so that it crumples.</returns>
        internal bool PassTime(GroundPosition target)
        {
            if (!Stands)
            {
                if (RestLeft > 0) RestLeft--;
                return false;
            }

            Clock++;
            if (StrikeFrame == 0) return false;
            if (Copies == null) return true;

            // Nobody bumps into paper, so somebody can stand exactly where it does. Then it keeps the way it looked.
            if (StrikeFrame == 1 && !target.Equals(Place)) Aim = Place.To(target);
            var step = Copies.AdvanceOnFrame(StrikeFrame);
            if (step != 0) Place = Place.MovedAlong(Aim, step);
            return !IsDangerous;
        }

        internal bool Reaches(FighterState target)
        {
            if (!IsStriking || Copies.Frames.PhaseAt(StrikeFrame) != MovePhase.Active || !target.CanBeHit) return false;

            var body = target.Data.Movement;
            var (ahead, aside) = Place.Locate(target.Position, Aim);
            return Copies.Hit.Box.Touches(ahead, aside, body.HurtRadius, body.Height, target.Height);
        }

        internal void Crumple()
        {
            Stands = false;
            RestLeft = _data.Rest;
        }

        /// <summary>For a new round.</summary>
        internal void Forget()
        {
            Stands = false;
            Copies = null;
            RestLeft = 0;
        }
    }
}
