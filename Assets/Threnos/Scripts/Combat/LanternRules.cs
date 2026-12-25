using System;

namespace Threnos.Combat
{
    /// <summary>How far a lantern that comes back flies, and whom it meets on its way home.</summary>
    internal static class LanternRules
    {
        /// <summary>As far as the move reaches, but never past the edge of the arena.</summary>
        public static int RangeOf(FighterState side, MoveData cast, int arenaRadius)
        {
            var (middle, aside) = side.Position.Locate(default, side.Aim);
            var half = GroundPosition.SquareRoot(Math.Max(0L, (long)arenaRadius * arenaRadius - (long)aside * aside));
            return Math.Max(0, Math.Min(cast.Hit.Box.Reach, middle + half));
        }

        public static bool MeetsTheOpponent(FighterState side) =>
            Meets(side, side.Opponent.Position, side.Opponent.Data.Movement.HurtRadius);

        public static bool Meets(FighterState side, GroundPosition place, int radius) =>
            side.LanternPlace.DistanceTo(place) <= side.Move.Hit.Box.Width + radius;

        /// <summary>Whether it still has to pass the opponent.</summary>
        /// <param name="room">Extra space around the opponent, for someone who wants to guard in time.</param>
        public static bool WillPassTheOpponent(FighterState side, int room)
        {
            room += RoomAround(side);
            var left = side.Position.DistanceTo(side.LanternPlace);
            var (ahead, aside) = side.Position.Locate(side.Opponent.Position, side.Aim);
            return ahead > 0 && ahead <= left + room && aside <= room;
        }

        private static int RoomAround(FighterState side) =>
            side.Move.Hit.Box.Width + side.Opponent.Data.Movement.HurtRadius;
    }
}
