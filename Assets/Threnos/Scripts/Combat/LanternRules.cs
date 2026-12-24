namespace Threnos.Combat
{
    /// <summary>What the moves of the lantern reach. They do not start at the fighter, or do not end there.</summary>
    internal static class LanternRules
    {
        /// <summary>Whether <paramref name="side"/>'s Reel or Flare reaches the opponent where they stand now.</summary>
        /// <param name="room">Extra space around the opponent, for someone who wants to guard in time.</param>
        public static bool Reaches(FighterState side, MoveData move, int room = 0)
        {
            var target = side.Opponent.Position;
            var radius = side.Opponent.Data.Movement.HurtRadius + room;
            return move.Effect == MoveEffect.Flare
                ? side.LanternPlace.DistanceTo(target) <= move.Hit.Box.Reach + radius
                : IsOnTheWayHome(side, target, move.Hit.Box.Width + radius);
        }

        /// <summary>Where a cast that met nobody lands.</summary>
        public static GroundPosition LandingPlace(FighterState side, MoveData cast, int arenaRadius) =>
            side.Position.MovedAlong(side.Aim, cast.Hit.Box.Reach).Within(arenaRadius);

        /// <summary>Whether a point lies within <paramref name="room"/> of the taut chain.</summary>
        private static bool IsOnTheWayHome(FighterState side, GroundPosition point, int room)
        {
            var from = side.LanternPlace;
            var length = from.DistanceTo(side.Position);
            // The fighter stands on the lantern, so there is no way for it to go.
            if (length == 0) return false;

            var (ahead, aside) = from.Locate(point, from.To(side.Position));
            return ahead >= -room && ahead <= length + room && aside <= room;
        }
    }
}
