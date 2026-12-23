using System;

namespace Threnos.Combat
{
    /// <summary>
    /// Plays one side by pressing the same buttons as a player. It sees what the other side does late, forgets to block and
    /// drops combos; how often comes from <see cref="MindData"/>. It knows its own fighter without delay.
    /// </summary>
    public sealed class OpponentMind
    {
        /// <summary>An attack looks dangerous a little beyond its real reach.</summary>
        private const int Caution = 150;
        private const int MarksWorthBursting = 3;

        /// <summary>Hitting back needs a move that comes out at least this fast, in ticks.</summary>
        private const int QuickStartup = 12;
        private const int LeastOpening = 4;

        private readonly MindData _data;
        private readonly SeededRandom _random;
        private readonly Glimpse[] _memory = new Glimpse[MindData.LongestReaction + 1];

        private int _now;
        private int _reaction;
        private int _attacksShown;
        private int _attacksSeen;
        private int _attacksPunished;
        private bool _wasReeling;

        /// <summary>Added to its chances to block, hit back and go on with a combo. It grows when it is hit and falls when it hits.</summary>
        private int _wariness;
        private Intent _intent;
        private int _ticksLeft;
        private AttackString _attack;
        private int _presses;
        private MoveData _lastMove;
        private bool _decided;
        private bool _hasPressed;

        public OpponentMind(MindData data, int seed)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _random = new SeededRandom(seed);
        }

        private enum Intent
        {
            Rest,
            Approach,
            Retreat,
            Guard,
        }

        public string Name => _data.Name;

        /// <summary>For a new round. Its luck goes on, so rounds differ.</summary>
        public void Forget(FighterState self)
        {
            _attacksShown = 0;
            _attacksSeen = 0;
            _attacksPunished = 0;
            _wasReeling = false;
            _wariness = 0;
            _attack = null;
            _lastMove = null;
            var first = Look(self.Opponent);
            for (var i = 0; i < _memory.Length; i++) _memory[i] = first;
            _reaction = _data.Reaction;
            Keep(Intent.Rest);
        }

        /// <summary>Call once per tick, before the fight's own tick.</summary>
        public FighterInput Decide(FighterState self)
        {
            Remember(self.Opponent);
            var seen = _memory[(_now - _reaction + _memory.Length) % _memory.Length];

            // What it plans while reeling comes after that, so the time for it does not run yet.
            var reeling = self.Action is FighterAction.HitStun or FighterAction.Caught or FighterAction.Down;
            if (!reeling) _ticksLeft--;
            if (reeling && !_wasReeling)
            {
                _wariness = Math.Min(_data.MostWariness, _wariness + _data.WarinessPerHit);
                Keep(_random.Chance(_data.BlockChance + _wariness) ? Intent.Guard : Intent.Rest);
            }

            _wasReeling = reeling;
            if (reeling) return Hold();

            if (self.Action == FighterAction.Attack) return Continue(self, seen);
            _attack = null;
            _lastMove = null;

            // While the row of strikes can go on, the guard stays up. After its last one is the moment to hit back.
            var isBlocking = self.Action == FighterAction.BlockStun;
            if (isBlocking && _ticksLeft < _data.Pause) Keep(Intent.Guard);
            if (isBlocking && self.Frame == self.StunTicks && self.HitBy.ChainsTo.Count == 0 &&
                _random.Chance(_data.PunishChance + _wariness) &&
                TryAttack(self, seen.Distance, QuickStartup))
                return Press(_attack.Presses[0]);

            if (seen.Attacks > _attacksSeen && IsDanger(seen))
            {
                _attacksSeen = seen.Attacks;
                NextReaction();
                var roll = _random.Next(100);
                var block = _data.BlockChance + _wariness;
                if (roll < block)
                {
                    _intent = Intent.Guard;
                    _ticksLeft = seen.Move.Frames.Total - seen.Frame;
                }
                else if (roll < block + _data.DodgeChance)
                {
                    return Sidestep();
                }
            }

            if (self.Action is FighterAction.Sidestep or FighterAction.BlockStun) return Hold();
            if (IsOpen(seen) && seen.Attacks > _attacksPunished)
            {
                _attacksPunished = seen.Attacks;
                if (_random.Chance(_data.PunishChance + _wariness) && TryAttack(self, seen.Distance, QuickStartup))
                    return Press(_attack.Presses[0]);
            }

            return _ticksLeft > 0 && !(_intent == Intent.Approach && seen.Distance <= _data.Ranges[0].Farthest)
                ? Hold()
                : Choose(self, seen);
        }

        private void Remember(FighterState player)
        {
            var before = _memory[_now];
            var glimpse = Look(player);
            if (glimpse.Move != null && (glimpse.Move != before.Move || glimpse.Frame < before.Frame)) _attacksShown++;
            glimpse.Attacks = _attacksShown;
            _now = (_now + 1) % _memory.Length;
            _memory[_now] = glimpse;
        }

        private static Glimpse Look(FighterState player) => new Glimpse
        {
            Action = player.Action,
            Move = player.Action == FighterAction.Attack ? player.Move : null,
            Frame = player.Frame,
            Distance = player.Position.DistanceTo(player.Opponent.Position),
        };

        private bool IsDanger(in Glimpse seen) => seen.Move != null &&
            seen.Distance <= seen.Move.Hit.Box.Reach + seen.Move.Advance + Caution;

        /// <summary>Whether the player is still recovering now, and not only in the late picture of it.</summary>
        private bool IsOpen(in Glimpse seen) => seen.Move != null &&
            seen.Move.Frames.PhaseAt(seen.Frame) == MovePhase.Recovery &&
            seen.Move.Frames.Total - seen.Frame - _reaction >= LeastOpening;

        /// <summary>During its own attack: the next press of the row, or a special once it sees that it hit.</summary>
        private FighterInput Continue(FighterState self, in Glimpse seen)
        {
            if (self.Move != _lastMove)
            {
                _lastMove = self.Move;
                _decided = false;
                _hasPressed = false;
            }

            if (!self.HasHit || self.Move.IsSpecial) return default;

            if (seen.Action == FighterAction.HitStun && !_decided)
            {
                _decided = true;
                _wariness = Math.Max(0, _wariness - _data.WarinessPerHit);
                if (_random.Chance(_data.SpecialChance))
                {
                    var special = PickSpecial(self);
                    if (special != FighterButtons.None)
                    {
                        _attack = null;
                        return Press(special);
                    }
                }
            }

            // One press for each move of the row, or the next one would replace it before it starts.
            if (_hasPressed || _attack == null || _presses >= _attack.Presses.Count) return default;
            if (!_random.Chance(_data.ComboChance + _wariness))
            {
                _attack = null;
                return default;
            }

            _hasPressed = true;
            return Press(_attack.Presses[_presses++]);
        }

        private FighterButtons PickSpecial(FighterState self)
        {
            if (CanPay(self, FighterButtons.Special3) && _random.Chance(_data.FinisherChance))
                return FighterButtons.Special3;
            if (self.Opponent.Marks >= MarksWorthBursting && CanPay(self, FighterButtons.Special2))
                return FighterButtons.Special2;
            return CanPay(self, FighterButtons.Special1) ? FighterButtons.Special1 : FighterButtons.None;
        }

        private static bool CanPay(FighterState self, FighterButtons press)
        {
            var move = Starter(self, press);
            return move != null && move.Cost <= self.Power;
        }

        private static MoveData Starter(FighterState self, FighterButtons press) =>
            self.Data.FindStarter(press & FighterButtons.Attacks, press & ~FighterButtons.Attacks);

        private FighterInput Choose(FighterState self, in Glimpse seen)
        {
            NextReaction();
            var habits = HabitsAt(seen.Distance);
            var roll = _random.Next(habits.Total);
            if ((roll -= habits.Attack) < 0 && TryAttack(self, seen.Distance, int.MaxValue)) return Press(_attack.Presses[0]);
            if (roll < 0)
            {
                Keep(Intent.Approach);
                return Hold();
            }

            if ((roll -= habits.Sidestep) < 0) return Sidestep();
            if ((roll -= habits.Approach) < 0) Keep(Intent.Approach);
            else if ((roll -= habits.Retreat) < 0) Keep(Intent.Retreat);
            else if (roll - habits.Guard < 0) Keep(Intent.Guard);
            else Keep(Intent.Rest);
            return Hold();
        }

        private RangeHabits HabitsAt(int distance)
        {
            for (var i = 0; i < _data.Ranges.Count; i++)
            {
                if (distance <= _data.Ranges[i].Farthest) return _data.Ranges[i];
            }

            return _data.Ranges[_data.Ranges.Count - 1];
        }

        /// <summary>Picks a row of presses that seems to reach, by weight.</summary>
        private bool TryAttack(FighterState self, int distance, int mostStartup)
        {
            var total = 0;
            for (var i = 0; i < _data.Attacks.Count; i++)
            {
                if (Suits(_data.Attacks[i], self, distance, mostStartup)) total += _data.Attacks[i].Weight;
            }

            if (total == 0) return false;

            var roll = _random.Next(total);
            for (var i = 0; i < _data.Attacks.Count; i++)
            {
                if (!Suits(_data.Attacks[i], self, distance, mostStartup)) continue;

                roll -= _data.Attacks[i].Weight;
                if (roll >= 0) continue;

                _attack = _data.Attacks[i];
                _presses = 1;
                Keep(Intent.Rest);
                return true;
            }

            throw new InvalidOperationException("The weights do not add up.");
        }

        private static bool Suits(AttackString attack, FighterState self, int distance, int mostStartup)
        {
            var move = Starter(self, attack.Presses[0]);
            return distance <= attack.Farthest && move != null && move.Cost <= self.Power &&
                move.Frames.Startup <= mostStartup;
        }

        private void Keep(Intent intent)
        {
            _intent = intent;
            _ticksLeft = _data.Pause + _random.Next(_data.PauseSpread + 1);
        }

        private void NextReaction() => _reaction = _data.Reaction + _random.Next(_data.ReactionSpread + 1);

        private FighterInput Sidestep()
        {
            Keep(Intent.Rest);
            return Press(_random.Chance(50) ? FighterButtons.SidestepLeft : FighterButtons.SidestepRight);
        }

        private FighterInput Hold() => new FighterInput(
            _intent switch
            {
                Intent.Approach => FighterButtons.Forward,
                Intent.Retreat => FighterButtons.Back,
                Intent.Guard => FighterButtons.Guard,
                _ => FighterButtons.None,
            },
            FighterButtons.None);

        private static FighterInput Press(FighterButtons buttons) =>
            new FighterInput(buttons, buttons & (FighterButtons.Attacks | FighterButtons.Sidesteps));

        /// <summary>What the player was doing on one tick.</summary>
        private struct Glimpse
        {
            public FighterAction Action;
            public MoveData Move;
            public int Frame;
            public int Distance;

            /// <summary>How many attacks the player had started by then in this round.</summary>
            public int Attacks;
        }
    }
}
