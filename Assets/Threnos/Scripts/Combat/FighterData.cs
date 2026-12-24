using System;
using System.Collections.Generic;
using System.Linq;

namespace Threnos.Combat
{
    /// <summary>Everything that defines a fighter in combat. Checked once on load, so bad data fails early.</summary>
    public sealed class FighterData
    {
        private readonly MoveData[] _moves;

        public FighterData(
            string name, int health, int maxPower, int powerPerSecond, MovementData movement,
            IEnumerable<MoveData> moves, FinisherData finisher, StoreData store = null,
            LanternData lantern = null)
        {
            if (health < 1) throw new ArgumentOutOfRangeException(nameof(health), health, "Must be 1 or more.");
            if (maxPower < 1) throw new ArgumentOutOfRangeException(nameof(maxPower), maxPower, "Must be 1 or more.");
            if (powerPerSecond < 0)
                throw new ArgumentOutOfRangeException(nameof(powerPerSecond), powerPerSecond, "Must be 0 or more.");

            Name = name;
            Health = health;
            MaxPower = maxPower;
            PowerPerSecond = powerPerSecond;
            Movement = movement;
            Finisher = finisher;
            Store = store;
            Lantern = lantern;
            _moves = moves.ToArray();

            Validate();
        }

        private FighterData(string name, int health, MovementData movement)
        {
            Name = name;
            Health = health;
            MaxPower = 1;
            Movement = movement;
            _moves = Array.Empty<MoveData>();
        }

        /// <summary>The practice dummy: something to hit, with nothing to do itself.</summary>
        public static FighterData Dummy { get; } =
            new FighterData("Training dummy", 200, MovementData.Still(hurtRadius: 180, height: 1800));

        public string Name { get; }
        public int Health { get; }
        public int MaxPower { get; }

        /// <summary>Power gained by waiting, besides what each hit gives.</summary>
        public int PowerPerSecond { get; }

        public MovementData Movement { get; }

        /// <summary>Null when the fighter has no finisher.</summary>
        public FinisherData Finisher { get; }

        /// <summary>Null when the fighter cannot keep a strike.</summary>
        public StoreData Store { get; }

        /// <summary>Null when the fighter has no lantern.</summary>
        public LanternData Lantern { get; }

        public IReadOnlyList<MoveData> Moves => _moves;

        public MoveData FindMove(string id)
        {
            foreach (var move in _moves)
            {
                if (move.Id == id) return move;
            }

            return null;
        }

        /// <summary>The move a button starts. Down beats Forward; a direction nothing uses falls back to Any.</summary>
        /// <param name="isSwitched">See <see cref="FighterState.IsSwitched"/>.</param>
        public MoveData FindStarter(FighterButtons button, FighterButtons held, bool isSwitched = false)
        {
            MoveData best = null;
            foreach (var move in _moves)
            {
                if (move.Button == button && move.Direction != MoveDirection.ChainOnly) best = Better(best, move, held, isSwitched);
            }

            return best;
        }

        /// <summary>The move a button starts out of a dash forward, or null.</summary>
        public MoveData FindDashAttack(FighterButtons button)
        {
            foreach (var move in _moves)
            {
                if (move.Button == button && move.Direction == MoveDirection.Dash) return move;
            }

            return null;
        }

        /// <summary>The move a press continues <paramref name="current"/> with, or null.</summary>
        public MoveData FindFollowUp(
            MoveData current, FighterButtons button, FighterButtons held, bool isSwitched = false)
        {
            MoveData best = null;
            for (var i = 0; i < current.ChainsTo.Count; i++)
            {
                var move = FindMove(current.ChainsTo[i]);
                if (move.Button == button) best = Better(best, move, held, isSwitched);
            }

            return best;
        }

        private static MoveData Better(MoveData best, MoveData move, FighterButtons held, bool isSwitched) =>
            Fit(move, held, isSwitched) > (best == null ? 0 : Fit(best, held, isSwitched)) ? move : best;

        /// <summary>Of two moves with the same input, the one that needs a stored strike or a planted lantern comes first.</summary>
        private static int Fit(MoveData move, FighterButtons held, bool isSwitched)
        {
            var fit = 2 * Fit(move, held);
            if (move.ThrowsLantern && isSwitched) return 0;
            if (!move.NeedsSwitch || fit == 0) return fit;
            return isSwitched ? fit + 1 : 0;
        }

        /// <summary>0 means the held direction does not allow the move.</summary>
        private static int Fit(MoveData move, FighterButtons held) => move.Direction switch
        {
            MoveDirection.Down => (held & FighterButtons.Down) != 0 ? 3 : 0,
            MoveDirection.Forward => (held & FighterButtons.Forward) != 0 ? 2 : 0,
            MoveDirection.Command or MoveDirection.Dash => 0,
            _ => 1,
        };

        private void Validate()
        {
            if (_moves.Length == 0) throw new ArgumentException($"{Name} has no moves.");

            foreach (var move in _moves)
            {
                if (FindMove(move.Id) != move) throw new ArgumentException($"Two moves share the id '{move.Id}'.");
                if (move.Direction != MoveDirection.ChainOnly &&
                    _moves.Any(other => other != move && SameInput(move, other)))
                    throw new ArgumentException($"Move '{move.Id}' has the same input as another move.");
                if (move.Cost > MaxPower)
                    throw new ArgumentException($"Move '{move.Id}' costs more power than {Name} can hold.");
                if (move.Effect == MoveEffect.Finisher) ValidateFinisher(move);
                if (move.Effect is MoveEffect.Return or MoveEffect.Catch && Store == null)
                    throw new ArgumentException($"Move '{move.Id}' needs store data.");
                if ((move.ThrowsLantern || move.Effect is MoveEffect.Reel or MoveEffect.Flare) && Lantern == null)
                    throw new ArgumentException($"Move '{move.Id}' needs lantern data.");
                ValidateChain(move);
            }
        }

        private void ValidateChain(MoveData move)
        {
            var followUps = new List<MoveData>();
            foreach (var id in move.ChainsTo)
            {
                var next = FindMove(id);
                if (next == null)
                    throw new ArgumentException($"Move '{move.Id}' chains to '{id}', which does not exist.");
                if (next.IsSpecial)
                    throw new ArgumentException($"Move '{move.Id}' lists special '{id}'; any hit can already do that.");
                if (followUps.Any(other => SameInput(next, other)))
                    throw new ArgumentException($"Move '{move.Id}' chains to two moves with the same input.");
                followUps.Add(next);
            }
        }

        private void ValidateFinisher(MoveData move)
        {
            if (Finisher == null) throw new ArgumentException($"Move '{move.Id}' needs finisher data.");
            if (Finisher.Strikes * Finisher.StrikeDamage > move.Hit.Damage)
                throw new ArgumentException($"The strikes of '{move.Id}' deal more than its total damage.");
        }

        private static bool SameInput(MoveData a, MoveData b) =>
            a.Button == b.Button && a.Direction == b.Direction && a.Command.SequenceEqual(b.Command) &&
            a.NeedsSwitch == b.NeedsSwitch;
    }
}
