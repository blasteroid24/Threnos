using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>
    /// Plays one side by pressing the same buttons as a player. It sees what the other side does late, forgets to block and
    /// drops combos; how often comes from <see cref="MindData"/>. What it likes to do comes from the <see cref="HabitsData"/> of its
    /// fighter. It knows its own fighter without delay.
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

        /// <summary>When it knows that a bomb is about to burst, its guard goes up so many ticks before.</summary>
        private const int GuardBeforeBurst = 14;

        /// <summary>Added to its chance to guard when it gets up from the floor.</summary>
        private const int CareWhenRising = 30;

        /// <summary>After guarding: any slower, and the player's fastest strike would come out first.</summary>
        private const int FasterThanAStrike = 4;

        /// <summary>A guarded strike this easy to punish is worth it, even if the player could still go on with another one.</summary>
        private const int WideOpening = 9;

        /// <summary>A dash is a direction pressed, let go and pressed again, one tick each.</summary>
        private const int FlickTicks = 3;

        /// <summary>Out of a hundred times that it is ready for a row it knows. The other times it guards.</summary>
        private const int HitsFirst = 25;

        /// <summary>Hitting first while the player still walks in needs a move that comes out at least this fast, in ticks.</summary>
        private const int KeepsAwayStartup = 16;

        /// <summary>In ticks. Long enough for the player to begin.</summary>
        private const int WaitsForTheRow = 40;

        private readonly MindData _data;
        private readonly HabitsData _habits;
        private readonly SeededRandom _random;
        private readonly Glimpse[] _memory = new Glimpse[MindData.LongestReaction + 1];

        /// <summary>What the player keeps doing. Unlike the rest, it lasts for the whole match.</summary>
        private readonly RowMemory _rows = new RowMemory();

        /// <summary>Strikes it guarded and answered in this round, only to run into the next one of the row. It waits those rows out.</summary>
        private readonly List<MoveData> _traps = new List<MoveData>();
        private MoveData _answered;

        /// <summary>How often each strike has caught it in this round, by the number of the move, and whether it recognizes the one
        /// coming now.</summary>
        private int[] _caughtBy = Array.Empty<int>();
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

        /// <summary>Whether it saw a paper bomb burning on the last tick, and whether it will guard against this one.</summary>
        private bool _sawBomb;
        private bool _mindsBomb;
        private bool _decided;
        private bool _hasPressed;
        private int _ticksSinceStrike;

        public OpponentMind(MindData data, int seed)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _habits = data.Habits;
            _random = new SeededRandom(seed);
        }

        private enum Intent
        {
            Rest,
            Approach,
            Retreat,
        }

        public string Id => _data.Id;

        /// <summary>For a new match, before <see cref="Forget"/>. It does not know this player's habits yet.</summary>
        public void Meet(FighterState self)
        {
            _habits.CheckAgainst(self.Data);
            _rows.Forget(self.Opponent.Data);
        }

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
            var moves = self.Opponent.Data.Moves.Count;
            if (_traps.Capacity < moves) _traps.Capacity = moves;
            if (_caughtBy.Length != moves + 1) _caughtBy = new int[moves + 1];
            else Array.Clear(_caughtBy, 0, _caughtBy.Length);
            _attacksRecognized = 0;
            _recognizes = false;
            _rows.StartRound();
            _wasGrabbed = false;
            _doubtsStaying = false;
            _sawBomb = false;
            _mindsBomb = false;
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

        internal void SaveOrRestore(SavedMoment moment, FighterState self)
        {
            var own = self.Data;
            var player = self.Opponent.Data;
            _random.SaveOrRestore(moment);
            moment.Keep(_traps, player, nameof(_traps));
            _answered = moment.Keep(_answered, player, nameof(_answered));
            moment.Keep(_caughtBy, nameof(_caughtBy));
            _attacksRecognized = moment.Keep(_attacksRecognized, nameof(_attacksRecognized));
            _recognizes = moment.Keep(_recognizes, nameof(_recognizes));
            moment.Enter(nameof(_rows));
            _rows.SaveOrRestore(moment, player);
            moment.Leave();
            _now = moment.Keep(_now, nameof(_now));
            _reaction = moment.Keep(_reaction, nameof(_reaction));
            _attacksShown = moment.Keep(_attacksShown, nameof(_attacksShown));
            _attacksSeen = moment.Keep(_attacksSeen, nameof(_attacksSeen));
            _attacksPunished = moment.Keep(_attacksPunished, nameof(_attacksPunished));
            _wasReeling = moment.Keep(_wasReeling, nameof(_wasReeling));
            _wariness = moment.Keep(_wariness, nameof(_wariness));
            _intent = (Intent)moment.Keep((int)_intent, nameof(_intent));
            _ticksLeft = moment.Keep(_ticksLeft, nameof(_ticksLeft));
            _attack = Keep(moment, _attack);
            _presses = moment.Keep(_presses, nameof(_presses));
            _special = moment.Keep(_special, own, nameof(_special));
            _specialPresses = moment.Keep(_specialPresses, nameof(_specialPresses));
            _lastMove = moment.Keep(_lastMove, own, nameof(_lastMove));
            _flick = (FighterButtons)moment.Keep((int)_flick, nameof(_flick));
            _flickTicksLeft = moment.Keep(_flickTicksLeft, nameof(_flickTicksLeft));
            _dashAttack = (FighterButtons)moment.Keep((int)_dashAttack, nameof(_dashAttack));
            _wasGrabbed = moment.Keep(_wasGrabbed, nameof(_wasGrabbed));
            _doubtsStaying = moment.Keep(_doubtsStaying, nameof(_doubtsStaying));
            _sawBomb = moment.Keep(_sawBomb, nameof(_sawBomb));
            _mindsBomb = moment.Keep(_mindsBomb, nameof(_mindsBomb));
            _decided = moment.Keep(_decided, nameof(_decided));
            _hasPressed = moment.Keep(_hasPressed, nameof(_hasPressed));
            _ticksSinceStrike = moment.Keep(_ticksSinceStrike, nameof(_ticksSinceStrike));
            for (var i = 0; i < _memory.Length; i++)
            {
                ref var glimpse = ref _memory[i];
                glimpse.Action = (FighterAction)moment.Keep((int)glimpse.Action, nameof(glimpse.Action));
                glimpse.Move = moment.Keep(glimpse.Move, player, nameof(glimpse.Move));
                glimpse.Frame = moment.Keep(glimpse.Frame, nameof(glimpse.Frame));
                glimpse.Distance = moment.Keep(glimpse.Distance, nameof(glimpse.Distance));
                glimpse.BombTicks = moment.Keep(glimpse.BombTicks, nameof(glimpse.BombTicks));
                glimpse.Attacks = moment.Keep(glimpse.Attacks, nameof(glimpse.Attacks));
            }
        }

        /// <summary>A row of presses is kept as its place in the list, counted from 1.</summary>
        private AttackString Keep(SavedMoment moment, AttackString attack)
        {
            var number = 0;
            for (var i = 0; i < _habits.Attacks.Count; i++)
            {
                if (_habits.Attacks[i] == attack) number = i + 1;
            }

            number = moment.Keep(number, nameof(_attack));
            return number == 0 ? null : _habits.Attacks[number - 1];
        }

        /// <summary>Call once per tick, before the fight's own tick.</summary>
        public FighterInput Decide(FighterState self)
        {
            Remember(self.Opponent);
            var seen = SeenAfter(_reaction);
            var earliest = SeenAfter(_data.Reaction);
            _rows.See(earliest.Move, earliest.Attacks);
            if (earliest.Attacks > _attacksSeen && Recognizes(self, earliest)) seen = earliest;

            // What it plans while reeling comes after that, so the time for it does not run yet.
            var reeling = self.Action is
                FighterAction.HitStun or FighterAction.Airborne or FighterAction.Caught or FighterAction.Down;
            if (!reeling) _ticksLeft--;
            if (reeling && !_wasReeling)
            {
                _wariness = Math.Min(_data.MostWariness, _wariness + _data.WarinessPerHit);
                LearnFrom(self.HitBy);
                _wasGrabbed |= self.HitBy.Effect == MoveEffect.Grab;
                _caughtBy[self.Opponent.Data.NumberOf(self.HitBy)]++;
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
            var opening = OpeningAfter(self, _lastMove);
            // An attack was its whole plan. Standing about after it would hand the turn back.
            if (_lastMove != null) _ticksLeft = 0;
            _lastMove = null;
            if (opening > 0 && _random.Chance(_data.PunishChance) && TryAttack(self, seen, seen.Distance, opening)) return StartAttack(self);

            // Holding back is also the guard. While the row of strikes can go on, it stays up. After its last one is the moment to hit back.
            var isBlocking = self.Action == FighterAction.BlockStun;
            if (isBlocking && _ticksLeft < _data.Pause) Keep(Intent.Retreat);
            if (isBlocking && self.Frame == self.StunTicks && IsOver(self) &&
                _random.Chance(_data.PunishChance + _wariness) &&
                TryAttack(self, seen, seen.Distance + FeltPush(self), SafeStartup(self.HitBy)))
            {
                _answered = self.HitBy;
                return StartAttack(self);
            }

            if (seen.Attacks > _attacksSeen && IsDanger(seen))
            {
                _attacksSeen = seen.Attacks;
                NextReaction();
                var answer = PickAnswer(self, seen);
                if (answer != null) return StartMove(answer);

                var roll = _random.Next(100);
                var block = _data.BlockChance + _wariness;
                if (KnowsTheRow && _rows.Has(seen.Move)) block = Math.Max(block, _data.RowChance);
                var isBomb = seen.Move.Effect == MoveEffect.Toss;
                if (roll < block && !isBomb)
                {
                    _intent = Intent.Retreat;
                    _ticksLeft = TicksOfDanger(seen);
                    _doubtsStaying = _wasGrabbed;
                }
                else if (roll < block + (isBomb ? 0 : _data.DodgeChance) && (!isBomb || KnowsBombs(self) || _random.Chance(_data.RecognizeChance)))
                {
                    // A guard does not keep a bomb from sticking to it.
                    return Sidestep();
                }
            }

            // Decided once for each bomb, so that some of them catch it.
            if (seen.BombTicks > 0 && !_sawBomb) _mindsBomb = _random.Chance(_data.BlockChance + _wariness);
            _sawBomb = seen.BombTicks > 0;
            var burstsIn = seen.BombTicks - _reaction;
            if (_sawBomb && _mindsBomb && (burstsIn <= GuardBeforeBurst || KnowsBombs(self)))
            {
                _intent = Intent.Retreat;
                _ticksLeft = Math.Max(1, burstsIn + 1);
            }

            if (self.Action is FighterAction.Sidestep or FighterAction.BlockStun or FighterAction.DashForward or
                FighterAction.DashBack) return Hold();
            if (IsOpen(seen) && seen.Attacks > _attacksPunished)
            {
                _attacksPunished = seen.Attacks;
                if (_random.Chance(_data.PunishChance + _wariness) && TryAttack(self, seen, seen.Distance, QuickStartup))
                    return StartAttack(self);
            }

            if (_doubtsStaying && seen.Distance <= _habits.Ranges[0].Farthest)
            {
                // A guard does not help against a grab. A quick strike or a step aside does.
                _doubtsStaying = false;
                if (_random.Chance(_data.RecognizeChance))
                    return TryAttack(self, seen, seen.Distance, QuickStartup) ? StartAttack(self) : Sidestep();
            }

            return _ticksLeft > 0 && !(_intent == Intent.Approach && seen.Distance <= _habits.Ranges[0].Farthest)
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
        private bool Recognizes(FighterState self, in Glimpse glimpse)
        {
            if (glimpse.Move == null) return false;
            if (glimpse.Attacks == _attacksRecognized) return _recognizes;

            _attacksRecognized = glimpse.Attacks;
            _recognizes = TimesCaughtBy(self, glimpse.Move) >= _data.RecognizeAfter && _random.Chance(_data.RecognizeChance);
            return _recognizes;
        }

        private int TimesCaughtBy(FighterState self, MoveData move) => _caughtBy[self.Opponent.Data.NumberOf(move)];

        private static Glimpse Look(FighterState player)
        {
            var distance = player.Position.DistanceTo(player.Opponent.Position);
            return new Glimpse
            {
                Action = player.Action,
                Move = player.Action == FighterAction.Attack ? player.Move : null,
                Frame = player.Frame,
                Distance = distance,
                BombTicks = BombTicks(player),
            };
        }

        private static int BombTicks(FighterState player)
        {
            var bomb = player.Bomb;
            if (bomb == null || !(bomb.State is BombState.Stuck or BombState.Lying)) return 0;
            return bomb.IsNear(player.Opponent, player.Data.FindMove(MoveEffect.Burst), Caution) ? bomb.FuseLeft + 1 : 0;
        }

        /// <summary>Whoever has been caught by a few bursts no longer trusts the fuse: the next one can be pulled open at any moment.</summary>
        private bool KnowsBombs(FighterState self) =>
            TimesCaughtBy(self, self.Opponent.Data.FindMove(MoveEffect.Burst)) >= _data.RecognizeAfter;

        private bool IsDanger(in Glimpse seen) => seen.Move != null &&
            seen.Distance <= seen.Move.Hit.Box.Reach + seen.Move.Advance + Caution;

        private bool KnowsTheRow => _rows.Times >= _data.RowKnownAfter;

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
            if (KnowsTheRow && _rows.GoesOnAfter(guarded)) return false;
            if (KnowsTheRow && _rows.EndsWith(guarded)) return true;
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
                    var special = PickAfterHit(self, seen.Distance);
                    if (special != null)
                    {
                        _attack = null;
                        return StartMove(special);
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

        /// <returns>Null when nothing fits or there is no power for it.</returns>
        private MoveData PickAfterHit(FighterState self, int distance)
        {
            for (var i = 0; i < _habits.AfterHit.Count; i++)
            {
                var habit = _habits.AfterHit[i];
                var move = self.Data.FindMove(habit.Move);
                if (distance <= habit.Farthest && IsReady(self, move) && Dares(habit)) return move;
            }

            return null;
        }

        /// <returns>What it does about an attack it sees coming, besides guarding and stepping aside. Null for nothing.</returns>
        private MoveData PickAnswer(FighterState self, in Glimpse seen)
        {
            if (!self.IsFree) return null;

            for (var i = 0; i < _habits.WhenAttacked.Count; i++)
            {
                var habit = _habits.WhenAttacked[i];
                var move = self.Data.FindMove(habit.Move);
                if (move.Effect == MoveEffect.Catch && !move.Catches(seen.Move)) continue;
                if (seen.Distance <= habit.Farthest && IsReady(self, move) && Dares(habit)) return move;
            }

            return null;
        }

        private bool Dares(MoveHabit habit) => habit.Chance == MoveHabit.Always || _random.Chance(habit.Chance);

        /// <summary>Whether there is power for the move, and what it needs besides that.</summary>
        private static bool IsReady(FighterState self, MoveData move) => move.Cost <= self.Power && move.Effect switch
        {
            MoveEffect.Detonate => self.Opponent.Marks >= MarksWorthBursting,
            MoveEffect.Return => self.Stored > 0,
            MoveEffect.Toss => self.Bomb.CanBeThrown,
            MoveEffect.Burst => self.Bomb.State == BombState.Stuck,
            _ => true,
        };

        /// <summary>It feels at once when its own move has caught a strike or thrown the player into the air.</summary>
        /// <returns>How many ticks the player still cannot do anything about the next strike, or 0.</returns>
        private static int OpeningAfter(FighterState self, MoveData ended)
        {
            var player = self.Opponent;
            if (ended == null || player.HitBy != ended || !self.IsFree) return 0;

            var isHelpless = (ended.Effect == MoveEffect.Catch && player.Action == FighterAction.HitStun) ||
                (ended.Hit.Launch > 0 && player.Action == FighterAction.Airborne);
            return isHelpless ? Math.Max(0, player.StunTicks - player.Frame - 1) : 0;
        }

        private FighterInput StartAttack(FighterState self) => _attack.Move != null
            ? StartMove(self.Data.FindMove(_attack.Move))
            : StartRow(_attack.Presses[0]);

        private FighterInput StartRow(FighterButtons press)
        {
            if ((press & FighterButtons.DashForward) == 0) return Press(press);

            _dashAttack = press & FighterButtons.Attacks;
            return StartDash(FighterButtons.Forward);
        }

        /// <summary>It has to press the same as a player, and for a row of presses that means the same strikes on the way.</summary>
        private FighterInput StartMove(MoveData move)
        {
            if (move.Command.Count == 0) return Press(move.Button | DirectionOf(move));

            _special = move;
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

        private static FighterButtons DirectionOf(MoveData move) => move.Direction switch
        {
            MoveDirection.Forward => FighterButtons.Forward,
            MoveDirection.Down => FighterButtons.Down,
            _ => FighterButtons.None,
        };

        private static MoveData Starter(FighterState self, FighterButtons press) => (press & FighterButtons.DashForward) != 0
            ? self.Data.FindDashAttack(press & FighterButtons.Attacks)
            : self.Data.FindStarter(press & FighterButtons.Attacks, press & ~FighterButtons.Attacks, self.HasSomethingOut);

        private FighterInput Choose(FighterState self, in Glimpse seen)
        {
            NextReaction();
            if (seen.Action == FighterAction.Down)
            {
                // Nobody can be hit on the floor, so it waits for them. With its guard up if it knows what comes then.
                Keep(KnowsTheRow && _random.Chance(_data.RowChance) ? Intent.Retreat : Intent.Rest);
                return Hold();
            }

            if (KnowsTheRow && _random.Chance(_data.RowChance))
            {
                // It need not wait until it sees the row begin. It hits first or has its guard up in time.
                var isNear = seen.Distance <= _rows.Reach + Caution;
                if ((isNear || seen.Action == FighterAction.WalkForward) && _random.Chance(HitsFirst) &&
                    TryAttack(self, seen, seen.Distance, isNear ? QuickStartup : KeepsAwayStartup)) return StartAttack(self);
                if (isNear)
                {
                    Keep(Intent.Retreat);
                    _ticksLeft = Math.Max(_ticksLeft, WaitsForTheRow);
                    return Hold();
                }
            }

            if (seen.Distance <= _habits.Ranges[0].Farthest && _random.Chance(_wariness))
            {
                // It has been caught here before, so it guards first and waits for its turn.
                Keep(Intent.Retreat);
                return Hold();
            }

            if (self.Bomb != null && self.Bomb.State == BombState.Stuck)
            {
                // While its bomb burns on the player there is nothing to wait for.
                if (TryAttack(self, seen, seen.Distance, int.MaxValue)) return StartAttack(self);
                Keep(Intent.Approach);
                return Hold();
            }

            var habits = HabitsAt(seen.Distance);
            var roll = _random.Next(habits.Total);
            if ((roll -= habits.Attack) < 0 && TryAttack(self, seen, seen.Distance, int.MaxValue)) return StartAttack(self);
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
            (_intent == Intent.Retreat || (_intent == Intent.Approach && seen.Distance > _habits.Ranges[0].Farthest)) &&
            _random.Chance(_habits.DashChance);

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
            for (var i = 0; i < _habits.Ranges.Count; i++)
            {
                if (distance <= _habits.Ranges[i].Farthest) return _habits.Ranges[i];
            }

            return _habits.Ranges[_habits.Ranges.Count - 1];
        }

        /// <summary>Picks one of its attacks that seems to reach, by weight.</summary>
        /// <param name="distance">How far away it believes the player to be.</param>
        /// <param name="mostStartup">For hitting back in time. Without a limit it also takes what hits nobody by itself.</param>
        private bool TryAttack(FighterState self, in Glimpse seen, int distance, int mostStartup)
        {
            var isOnGuard = seen.Action is FighterAction.Guard or FighterAction.BlockStun or FighterAction.WalkBack;
            var total = 0;
            for (var i = 0; i < _habits.Attacks.Count; i++)
            {
                if (Suits(_habits.Attacks[i], self, distance, mostStartup)) total += WeightOf(_habits.Attacks[i], isOnGuard);
            }

            if (total == 0) return false;

            var roll = _random.Next(total);
            for (var i = 0; i < _habits.Attacks.Count; i++)
            {
                if (!Suits(_habits.Attacks[i], self, distance, mostStartup)) continue;

                roll -= WeightOf(_habits.Attacks[i], isOnGuard);
                if (roll >= 0) continue;

                _attack = _habits.Attacks[i];
                _presses = 1;
                Keep(Intent.Rest);
                return true;
            }

            throw new InvalidOperationException("The weights do not add up.");
        }

        private static int WeightOf(AttackString attack, bool isOnGuard) => isOnGuard ? attack.WeightOnGuard : attack.Weight;

        private bool Suits(AttackString attack, FighterState self, int distance, int mostStartup)
        {
            if (distance < attack.Nearest || distance > attack.Farthest) return false;
            if (attack.Move == null && EndsARow(attack.Presses[0])) return false;

            var move = attack.Move != null ? self.Data.FindMove(attack.Move) : Starter(self, attack.Presses[0]);
            if (move == null || !IsReady(self, move)) return false;
            if (mostStartup == int.MaxValue) return true;

            var startup = move.Frames.Startup + (move.Direction == MoveDirection.Dash ? FlickTicks : 0);
            return startup <= mostStartup && move.Effect is not (MoveEffect.Catch or MoveEffect.Toss);
        }

        /// <summary>A strike, a step forward and a Light would be a special that it did not mean to pay for.</summary>
        private bool EndsARow(FighterButtons press) =>
            press == FighterButtons.Light && _intent == Intent.Approach && _ticksSinceStrike <= CommandReader.LongestGap;

        /// <summary>How long a guard has to stay up: what is thrown still has to fly.</summary>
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

            /// <summary>Ticks until the player's bomb bursts by itself and reaches it. 0 without one.</summary>
            public int BombTicks;

            /// <summary>How many attacks the player had started by then in this round.</summary>
            public int Attacks;
        }
    }
}
