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
            string id, int health, int maxPower, int powerPerSecond, MovementData movement,
            IEnumerable<MoveData> moves, FinisherData finisher, StoreData store = null,
            ArmorData armor = null, BombData bomb = null)
        {
            if (health < 1) throw new ArgumentOutOfRangeException(nameof(health), health, "Must be 1 or more.");
            if (maxPower < 1) throw new ArgumentOutOfRangeException(nameof(maxPower), maxPower, "Must be 1 or more.");
            if (powerPerSecond < 0)
                throw new ArgumentOutOfRangeException(nameof(powerPerSecond), powerPerSecond, "Must be 0 or more.");

            Id = id;
            Health = health;
            MaxPower = maxPower;
            PowerPerSecond = powerPerSecond;
            Movement = movement;
            Finisher = finisher;
            Store = store;
            Armor = armor;
            Bomb = bomb;
            _moves = moves.ToArray();

            Validate();
        }

        private FighterData(string id, int health, MovementData movement)
        {
            Id = id;
            Health = health;
            MaxPower = 1;
            Movement = movement;
            _moves = Array.Empty<MoveData>();
        }

        /// <summary>The practice dummy: something to hit, with nothing to do itself.</summary>
        public static FighterData Dummy { get; } =
            new FighterData("dummy", 200, MovementData.Still(hurtRadius: 180, height: 1800));

        /// <summary>The name of the file, and where everything else about this fighter is found by.</summary>
        public string Id { get; }

        public int Health { get; }
        public int MaxPower { get; }

        /// <summary>Power gained by waiting, besides what each hit gives.</summary>
        public int PowerPerSecond { get; }

        public MovementData Movement { get; }

        /// <summary>Null when the fighter has no finisher.</summary>
        public FinisherData Finisher { get; }

        /// <summary>Null when the fighter cannot keep a strike.</summary>
        public StoreData Store { get; }

        /// <summary>Null for everybody who wears no stone.</summary>
        public ArmorData Armor { get; }

        /// <summary>Null for everybody who throws no paper bomb.</summary>
        public BombData Bomb { get; }

        public IReadOnlyList<MoveData> Moves => _moves;

        public MoveData FindMove(string id)
        {
            foreach (var move in _moves)
            {
                if (move.Id == id) return move;
            }

            return null;
        }

        /// <summary>The place of a move in this fighter's list, counted from 1, and 0 for none. The same on every device that has the
        /// same file.</summary>
        internal int NumberOf(MoveData move)
        {
            if (move == null) return 0;

            for (var i = 0; i < _moves.Length; i++)
            {
                if (_moves[i] == move) return i + 1;
            }

            throw new ArgumentException($"{Id} has no move '{move.Id}'.", nameof(move));
        }

        internal MoveData MoveNumbered(int number) => number == 0 ? null : _moves[number - 1];

        /// <summary>The first move with this effect, or null.</summary>
        public MoveData FindMove(MoveEffect effect)
        {
            foreach (var move in _moves)
            {
                if (move.Effect == effect) return move;
            }

            return null;
        }

        /// <summary>The move a button starts. Down beats Forward; a direction nothing uses falls back to Any.</summary>
        /// <param name="hasOut">Whether the fighter has something out that a move can use: a strike to give back, or a bomb.</param>
        public MoveData FindStarter(FighterButtons button, FighterButtons held, bool hasOut = false)
        {
            MoveData best = null;
            foreach (var move in _moves)
            {
                if (move.Button == button && move.Direction != MoveDirection.ChainOnly) best = Better(best, move, held, hasOut);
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
            MoveData current, FighterButtons button, FighterButtons held, bool hasOut = false)
        {
            MoveData best = null;
            for (var i = 0; i < current.ChainsTo.Count; i++)
            {
                var move = FindMove(current.ChainsTo[i]);
                if (move.Button == button) best = Better(best, move, held, hasOut);
            }

            return best;
        }

        private static MoveData Better(MoveData best, MoveData move, FighterButtons held, bool hasOut) =>
            Fit(move, held, hasOut) > (best == null ? 0 : Fit(best, held, hasOut)) ? move : best;

        /// <summary>Of two moves with the same input, the one that uses what the fighter has out comes first.</summary>
        private static int Fit(MoveData move, FighterButtons held, bool hasOut)
        {
            var fit = 2 * Fit(move, held);
            if (!move.NeedsSomethingOut || fit == 0) return fit;
            return hasOut ? fit + 1 : 0;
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
            if (_moves.Length == 0) throw new ArgumentException($"{Id} has no moves.");

            foreach (var move in _moves)
            {
                if (FindMove(move.Id) != move) throw new ArgumentException($"Two moves share the id '{move.Id}'.");
                if (move.Direction != MoveDirection.ChainOnly &&
                    _moves.Any(other => other != move && SameInput(move, other)))
                    throw new ArgumentException($"Move '{move.Id}' has the same input as another move.");
                if (move.Cost > MaxPower)
                    throw new ArgumentException($"Move '{move.Id}' costs more power than {Id} can hold.");
                if (move.Effect == MoveEffect.Finisher) ValidateFinisher(move);
                if (move.Effect is MoveEffect.Return or MoveEffect.Catch && Store == null)
                    throw new ArgumentException($"Move '{move.Id}' needs store data.");
                if (move.Effect is MoveEffect.Toss or MoveEffect.Burst && Bomb == null)
                    throw new ArgumentException($"Move '{move.Id}' needs bomb data.");
                ValidateChain(move);
            }

            if (Bomb != null && _moves.Count(move => move.Effect == MoveEffect.Burst) != 1)
                throw new ArgumentException($"{Id} needs one move that bursts the bomb.");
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
            a.NeedsSomethingOut == b.NeedsSomethingOut;
    }
}
