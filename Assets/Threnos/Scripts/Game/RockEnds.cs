using System;
using Threnos.Combat;

namespace Threnos.Game
{
    /// <summary>Notices when a rock of one side breaks at the edge of the arena. Combat reports only the rocks that meet somebody.</summary>
    internal sealed class RockEnds
    {
        /// <summary>No rock flies farther than this, so one that has ended is not noticed again.</summary>
        private const int Gone = int.MaxValue;

        private int[] _flown = Array.Empty<int>();

        /// <summary>Call once per tick, also while the fight stands still.</summary>
        public bool BreaksNow(Fight fight, FighterState side)
        {
            if (_flown.Length != side.Rocks.Count)
            {
                _flown = new int[side.Rocks.Count];
                Array.Fill(_flown, Gone);
            }

            var hasBroken = false;
            for (var i = 0; i < _flown.Length; i++)
            {
                var rock = side.Rocks[i];
                // One that is taken away, because the round ends or a finisher starts, does not fly on that tick.
                hasBroken |= !rock.IsFlying && rock.Flown > _flown[i];
                _flown[i] = rock.IsFlying ? rock.Flown : Gone;
            }

            return hasBroken && !HasMetSomebody(fight, side);
        }

        private static bool HasMetSomebody(Fight fight, FighterState side)
        {
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var combatEvent = fight.Events[i];
                if (combatEvent.By == side && combatEvent.Move?.Effect == MoveEffect.Rocks &&
                    combatEvent.Kind is CombatEventKind.HitLanded or CombatEventKind.HitBlocked) return true;

                // A catch is reported by whoever catches, and the rock is gone with it.
                if (combatEvent.By != side && combatEvent.Kind == CombatEventKind.HitCaught) return true;
            }

            return false;
        }
    }
}
