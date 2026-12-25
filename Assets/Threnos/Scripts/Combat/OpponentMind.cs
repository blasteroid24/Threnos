using System;
using System.Collections.Generic;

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

        /// <summary>It sees rocks late too, so it holds its guard a little longer than they seem to need.</summary>
        private const int LateGuardTicks = 20;
        private const int MarksWorthBursting = 3;

        /// <summary>Hitting back needs a move that comes out at least this fast, in ticks.</summary>
        private const int QuickStartup = 12;
        private const int LeastOpening = 4;

        /// <summary>Paper this far beside the line to the player still seems to stand in the way.</summary>
        private const int PaperAside = 300;

        /// <summary>Added to its chance to guard when it gets up from the floor.</summary>
        private const int CareWhenRising = 30;

        /// <summary>After guarding: any slower, and the player's fastest strike would come out first.</summary>
        private const int FasterThanAStrike = 4;

        /// <summary>A guarded strike this easy to punish is worth it, even if the player could still go on with another one.</summary>
        private const int WideOpening = 9;

        /// <summary>A dash is a direction pressed, let go and pressed again, one tick each.</summary>
        private const int FlickTicks = 3;

        private readonly MindData _data;
        private readonly SeededRandom _random;
        private readonly Glimpse[] _memory = new Glimpse[MindData.LongestReaction + 1];

        /// <summary>Strikes it guarded and answered in this round, only to run into the next one of the row. It waits those rows out.</summary>
        private readonly List<MoveData> _traps = new List<MoveData>();
        private MoveData _answered;

        /// <summary>How often each strike has caught it in this round, and whether it recognizes the one coming now.</summary>
        private readonly Dictionary<MoveData, int> _caughtBy = new Dictionary<MoveData, int>();
        private int _attacksRecognized;
        private bool _recognizes;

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

        /// <summary>The special whose row of presses it is in the middle of, or null.</summary>
        private MoveData _special;
        private int _specialPresses;
        private MoveData _lastMove;

        /// <summary>The direction it is flicking twice for a dash, and the ticks of that still to come.</summary>
        private FighterButtons _flick;
        private int _flickTicksLeft;

        /// <summary>The strike it wants out of the dash it is starting, or none.</summary>
        private FighterButtons _dashAttack;
        /// <summary>Whether it was grabbed out of its guard in this round, and whether it still has to think about staying where it is.</summary>
        private bool _wasGrabbed;
        private bool _doubtsStaying;

        /// <summary>Whether it saw a paper decoy on the last tick, and whether it sees through this one.</summary>
        private bool _sawPaper;
        private bool _seesThroughPaper;

        /// <summary>Whether it has noticed that the decoy is about to strike.</summary>
        private bool _noticedPaper;
        private bool _decided;
        private bool _hasPressed;
        private int _ticksSinceStrike;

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
            _traps.Clear();
            _answered = null;
            _caughtBy.Clear();
            _attacksRecognized = 0;
            _recognizes = false;
            _wasGrabbed = false;
            _doubtsStaying = false;
            _sawPaper = false;
            _seesThroughPaper = false;
            _noticedPaper = false;
            _attack = null;
            _special = null;
            _lastMove = null;
            _flickTicksLeft = 0;
            _dashAttack = FighterButtons.None;
            _ticksSinceStrike = CommandReader.LongestGap;
            var first = Look(self.Opponent);
            for (var i = 0; i < _memory.Length; i++) _memory[i] = first;
            _reaction = _data.Reaction;
            Keep(Intent.Rest);
        }

        /// <summary>Call once per tick, before the fight's own tick.</summary>
        public FighterInput Decide(FighterState self)
        {
            Remember(self.Opponent);
            var seen = SeenAfter(_reaction);
            var earliest = SeenAfter(_data.Reaction);
            if (earliest.Attacks > _attacksSeen && Recognizes(earliest)) seen = earliest;

            // What it plans while reeling comes after that, so the time for it does not run yet.
            var reeling = self.Action is
                FighterAction.HitStun or FighterAction.Airborne or FighterAction.Caught or FighterAction.Down;
            if (!reeling) _ticksLeft--;
            if (reeling && !_wasReeling)
            {
                _wariness = Math.Min(_data.MostWariness, _wariness + _data.WarinessPerHit);
                LearnFrom(self.HitBy);
                _wasGrabbed |= self.HitBy.Effect == MoveEffect.Grab;
                _caughtBy[self.HitBy] = TimesCaughtBy(self.HitBy) + 1;
                var care = self.HitBy.Hit.Knockdown > 0 || self.Action == FighterAction.Airborne ? CareWhenRising : 0;
                Keep(_random.Chance(_data.BlockChance + _wariness + care) ? Intent.Retreat : Intent.Rest);
            }

            _wasReeling = reeling;
            if (reeling || self.Action == FighterAction.BlockStun)
            {
                _special = null;
                _flickTicksLeft = 0;
                _dashAttack = FighterButtons.None;
            }

            if (reeling) return Hold();

            _ticksSinceStrike = self.Action == FighterAction.Attack ? 0 : _ticksSinceStrike + 1;
            if (self.Action == FighterAction.Attack) return Continue(self, seen);
            if (_special != null) return PressOn();
            if (_flickTicksLeft > 0) return Flick();
            if (_dashAttack != FighterButtons.None)
            {
                var press = _dashAttack;
                _dashAttack = FighterButtons.None;
                return Press(press);
            }

            _attack = null;
            // An attack was its whole plan. Standing about after it would hand the turn back.
            if (_lastMove != null) _ticksLeft = 0;
            _lastMove = null;

            // Holding back is also the guard. While the row of strikes can go on, it stays up. After its last one is the moment to hit back.
            var isBlocking = self.Action == FighterAction.BlockStun;
            if (isBlocking && _ticksLeft < _data.Pause) Keep(Intent.Retreat);
            if (isBlocking && self.Frame == self.StunTicks && IsOver(self) &&
                _random.Chance(_data.PunishChance + _wariness) &&
                TryAttack(self, seen.Distance + FeltPush(self), SafeStartup(self.HitBy)))
            {
                _answered = self.HitBy;
                return StartAttack(self);
            }

            if (seen.Attacks > _attacksSeen && IsDanger(seen))
            {
                _attacksSeen = seen.Attacks;
                NextReaction();
                var roll = _random.Next(100);
                var block = _data.BlockChance + _wariness;
                if (roll < block)
                {
                    _intent = Intent.Retreat;
                    _ticksLeft = TicksOfDanger(seen);
                    _doubtsStaying = _wasGrabbed;
                }
                else if (roll < block + _data.DodgeChance)
                {
                    return Sidestep();
                }
            }

            // Decided once for each decoy, so that it is fooled by some of them.
            if (seen.HasPaper && !_sawPaper) _seesThroughPaper = _random.Chance(_data.RecognizeChance);
            _sawPaper = seen.HasPaper;
            if (seen.PaperDanger > 0 && _seesThroughPaper && !_noticedPaper && _random.Chance(_data.BlockChance + _wariness))
            {
                _intent = Intent.Retreat;
                _ticksLeft = seen.PaperDanger;
            }

            _noticedPaper = seen.PaperDanger > 0;
            if (self.Action is FighterAction.Sidestep or FighterAction.BlockStun or FighterAction.DashForward or
                FighterAction.DashBack) return Hold();
            if (IsOpen(seen) && seen.Attacks > _attacksPunished)
            {
                _attacksPunished = seen.Attacks;
                if (_random.Chance(_data.PunishChance + _wariness) && TryAttack(self, seen.Distance, QuickStartup))
                    return StartAttack(self);
            }

            if (_doubtsStaying && seen.Distance <= _data.Ranges[0].Farthest)
            {
                // A guard does not help against a grab. A quick strike or a step aside does.
                _doubtsStaying = false;
                if (_random.Chance(_data.RecognizeChance))
                    return TryAttack(self, seen.Distance, QuickStartup) ? StartAttack(self) : Sidestep();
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

        private Glimpse SeenAfter(int ticks) => _memory[(_now - ticks + _memory.Length) % _memory.Length];

        /// <summary>Whoever has been caught by the same strike before looks out for it. Decided once for each attack.</summary>
        private bool Recognizes(in Glimpse glimpse)
        {
            if (glimpse.Move == null) return false;
            if (glimpse.Attacks == _attacksRecognized) return _recognizes;

            _attacksRecognized = glimpse.Attacks;
            _recognizes = TimesCaughtBy(glimpse.Move) >= _data.RecognizeAfter && _random.Chance(_data.RecognizeChance);
            return _recognizes;
        }

        private int TimesCaughtBy(MoveData move) => _caughtBy.TryGetValue(move, out var times) ? times : 0;

        private static Glimpse Look(FighterState player)
        {
            var distance = player.Position.DistanceTo(player.Opponent.Position);
            return new Glimpse
            {
                Action = player.Action,
                Move = player.Action == FighterAction.Attack ? player.Move : null,
                Frame = player.Frame,
                Distance = distance,
                Nearest = Math.Min(distance, PaperInTheWay(player)),
                HasPaper = player.Decoy != null && player.Decoy.Stands,
                PaperDanger = PaperDanger(player),
            };
        }

        /// <summary>How far away the player's decoy stands, if it stands between the two. Otherwise nothing is in the way.</summary>
        private static int PaperInTheWay(FighterState player)
        {
            var decoy = player.Decoy;
            if (decoy == null || !decoy.Stands) return int.MaxValue;

            var self = player.Opponent.Position;
            var (ahead, aside) = self.Locate(decoy.Place, self.To(player.Position));
            return ahead > 0 && aside <= PaperAside ? ahead : int.MaxValue;
        }

        /// <summary>For how many more ticks the player's decoy can hit, once it shows that it will. 0 if it is too far away.</summary>
        private static int PaperDanger(FighterState player)
        {
            var decoy = player.Decoy;
            if (decoy == null || !(decoy.Warns || decoy.IsDangerous)) return 0;

            var strike = decoy.Copies;
            if (decoy.Place.DistanceTo(player.Opponent.Position) > strike.Hit.Box.Reach + strike.Advance + Caution) return 0;
            return player.Data.Decoy.Wait + strike.Frames.Startup + strike.Frames.Active - decoy.Clock;
        }

        private bool IsDanger(in Glimpse seen) => seen.Move != null &&
            seen.Distance <= seen.Move.Hit.Box.Reach + seen.Move.Advance + Caution;

        /// <summary>Its late picture is from before the hit it guarded, but it feels at once how far that pushed it.</summary>
        private static int FeltPush(FighterState self) => self.HitBy.Hit.PushBack / Fight.BlockedPushShare;

        /// <summary>The slowest answer to a guarded strike that still lands before the player's next one can.</summary>
        private static int SafeStartup(MoveData guarded) =>
            guarded.Frames.Active - (guarded.Hits - 1) * guarded.HitGap + guarded.Frames.Recovery - guarded.Hit.BlockStun + FasterThanAStrike;

        /// <summary>Whether it is worth hitting back after this guarded strike.</summary>
        private bool IsOver(FighterState self)
        {
            var guarded = self.HitBy;
            var player = self.Opponent;
            if (player.Move == guarded && !player.HasFinished(guarded)) return false;
            return guarded.ChainsTo.Count == 0 || (SafeStartup(guarded) >= WideOpening && !_traps.Contains(guarded));
        }

        private void LearnFrom(MoveData hit)
        {
            if (_answered != null && !_traps.Contains(_answered))
            {
                for (var i = 0; i < _answered.ChainsTo.Count; i++)
                {
                    if (_answered.ChainsTo[i] == hit.Id) _traps.Add(_answered);
                }
            }

            _answered = null;
        }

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

            // The next press counts from the end of the strike that the last one started.
            if (_special != null)
            {
                return self.Move.Frames.PhaseAt(self.Frame + 1) is MovePhase.Startup or MovePhase.Active
                    ? default
                    : PressOn();
            }

            if (!self.HasHit || self.Move.IsSpecial) return default;

            if (seen.Action is FighterAction.HitStun or FighterAction.Airborne && !_decided)
            {
                _decided = true;
                _wariness = Math.Max(0, _wariness - _data.WarinessPerHit);
                if (_random.Chance(_data.SpecialChance))
                {
                    var special = PickSpecial(self);
                    if (special != null)
                    {
                        _attack = null;
                        return StartSpecial(special);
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

        /// <returns>Null when there is no power for one.</returns>
        private MoveData PickSpecial(FighterState self)
        {
            var finisher = Payable(self, MoveEffect.Finisher);
            if (finisher != null && _random.Chance(_data.FinisherChance)) return finisher;

            var detonator = Payable(self, MoveEffect.Detonate);
            if (detonator != null && self.Opponent.Marks >= MarksWorthBursting) return detonator;
            return Payable(self, MoveEffect.PassThrough);
        }

        private static MoveData Payable(FighterState self, MoveEffect effect)
        {
            var moves = self.Data.Moves;
            for (var i = 0; i < moves.Count; i++)
            {
                if (moves[i].IsSpecial && moves[i].Effect == effect && moves[i].Cost <= self.Power) return moves[i];
            }

            return null;
        }

        private FighterInput StartAttack(FighterState self) => _attack.Special != null
            ? StartSpecial(self.Data.FindMove(_attack.Special))
            : StartRow(_attack.Presses[0]);

        private FighterInput StartRow(FighterButtons press)
        {
            if ((press & FighterButtons.DashForward) == 0) return Press(press);

            _dashAttack = press & FighterButtons.Attacks;
            return StartDash(FighterButtons.Forward);
        }

        /// <summary>It has to press the same row as a player, with the same strikes on the way.</summary>
        private FighterInput StartSpecial(MoveData special)
        {
            if (special.Command.Count == 0) return Press(special.Button);

            _special = special;
            _specialPresses = 0;
            return PressOn();
        }

        /// <summary>The next attack of the row, together with the direction before it.</summary>
        private FighterInput PressOn()
        {
            var row = _special.Command;
            var press = FighterButtons.None;
            while ((press & FighterButtons.Attacks) == 0) press |= row[_specialPresses++];
            if (_specialPresses == row.Count) _special = null;
            return new FighterInput(press, press);
        }

        private static MoveData Starter(FighterState self, FighterButtons press) => (press & FighterButtons.DashForward) != 0
            ? self.Data.FindDashAttack(press & FighterButtons.Attacks)
            : self.Data.FindStarter(press & FighterButtons.Attacks, press & ~FighterButtons.Attacks);

        private FighterInput Choose(FighterState self, in Glimpse seen)
        {
            NextReaction();
            if (seen.Action == FighterAction.Down)
            {
                // Nobody can be hit on the floor, so it waits for them.
                Keep(Intent.Rest);
                return Hold();
            }

            if (seen.Distance <= _data.Ranges[0].Farthest && _random.Chance(_wariness))
            {
                // It has been caught here before, so it guards first and waits for its turn.
                Keep(Intent.Retreat);
                return Hold();
            }

            // Paper that stands in the way is as good a target as the player.
            var nearest = _seesThroughPaper && seen.HasPaper ? seen.Nearest : seen.Distance;
            var habits = HabitsAt(nearest);
            var roll = _random.Next(habits.Total);
            if ((roll -= habits.Attack) < 0 && TryAttack(self, nearest, int.MaxValue)) return StartAttack(self);
            if (roll < 0)
            {
                Keep(Intent.Approach);
                return Hold();
            }

            if ((roll -= habits.Sidestep) < 0) return Sidestep();
            if ((roll -= habits.Approach) < 0) Keep(Intent.Approach);
            else if (roll - habits.Retreat < 0) Keep(Intent.Retreat);
            else Keep(Intent.Rest);
            return DashesNow(seen)
                ? StartDash(_intent == Intent.Approach ? FighterButtons.Forward : FighterButtons.Back)
                : Hold();
        }

        /// <summary>From too close, a dash forward would only push.</summary>
        private bool DashesNow(in Glimpse seen) =>
            (_intent == Intent.Retreat || (_intent == Intent.Approach && seen.Distance > _data.Ranges[0].Farthest)) &&
            _random.Chance(_data.DashChance);

        private FighterInput StartDash(FighterButtons direction)
        {
            _flick = direction;
            _flickTicksLeft = FlickTicks;
            return Flick();
        }

        private FighterInput Flick()
        {
            _flickTicksLeft--;
            return _flickTicksLeft == 1 ? default : new FighterInput(_flick, _flick);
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

        private bool Suits(AttackString attack, FighterState self, int distance, int mostStartup)
        {
            var move = attack.Special != null ? self.Data.FindMove(attack.Special) : Starter(self, attack.Presses[0]);
            if (attack.Special == null && EndsARow(attack.Presses[0])) return false;
            if (move == null) return false;

            var startup = move.Frames.Startup + (move.Direction == MoveDirection.Dash ? FlickTicks : 0);
            return distance <= attack.Farthest && move.Cost <= self.Power && startup <= mostStartup;
        }

        /// <summary>A strike, a step forward and a Light would be a special that it did not mean to pay for.</summary>
        private bool EndsARow(FighterButtons press) =>
            press == FighterButtons.Light && _intent == Intent.Approach && _ticksSinceStrike <= CommandReader.LongestGap;

        /// <summary>How long a guard has to stay up: rocks still have to fly after they are thrown.</summary>
        private static int TicksOfDanger(in Glimpse seen)
        {
            var frames = seen.Move.Frames;
            return seen.Move.Effect == MoveEffect.Rocks
                ? frames.Startup + frames.Active - seen.Frame + seen.Distance / seen.Move.FlySpeed + LateGuardTicks
                : frames.Total - seen.Frame;
        }

        private void Keep(Intent intent)
        {
            _intent = intent;
            _doubtsStaying = _wasGrabbed && intent != Intent.Approach;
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

            /// <summary>The distance to the player, or to a paper decoy in front of them.</summary>
            public int Nearest;

            public bool HasPaper;

            /// <summary>For how many more ticks the player's decoy could hit.</summary>
            public int PaperDanger;

            /// <summary>How many attacks the player had started by then in this round.</summary>
            public int Attacks;
        }
    }
}
