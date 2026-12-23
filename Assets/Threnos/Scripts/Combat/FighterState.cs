using System;

namespace Threnos.Combat
{
    /// <summary>A fighter's condition at the current tick. Only the fight itself changes it.</summary>
    public sealed class FighterState
    {
        /// <summary>Power on its way, in 60ths, because a tick charges less than one whole point.</summary>
        private int _charge;

        internal FighterState(FighterData data)
        {
            Data = data;
        }

        public FighterData Data { get; }
        public GroundPosition Position { get; internal set; }
        public int Health { get; private set; }
        public int Power { get; private set; }
        public FighterAction Action { get; internal set; }

        /// <summary>The move in progress, or null.</summary>
        public MoveData Move { get; private set; }

        /// <summary>The frame of the current attack, sidestep or finisher, counted from 1.</summary>
        public int Frame { get; internal set; }

        /// <summary>Which way the current or last sidestep goes.</summary>
        public bool SidestepsLeft { get; private set; }

        internal bool HasHit { get; set; }

        internal void Reset(GroundPosition position)
        {
            Position = position;
            Health = Data.Health;
            Power = 0;
            _charge = 0;
            Stand();
        }

        internal void Stand()
        {
            Action = FighterAction.Idle;
            Move = null;
            Frame = 0;
            HasHit = false;
        }

        internal void StartMove(MoveData move)
        {
            Action = FighterAction.Attack;
            Move = move;
            Frame = 1;
            HasHit = false;
        }

        internal void StartSidestep(bool left)
        {
            Stand();
            SidestepsLeft = left;
            Action = FighterAction.Sidestep;
            Frame = 1;
        }

        /// <summary>The finisher's own frames start on the next tick.</summary>
        internal void StartFinisher()
        {
            Action = FighterAction.Finisher;
            Frame = 0;
        }

        internal void SpendPower(int amount) => Power -= amount;

        internal void AddPower(int amount) => Power = Math.Min(Data.MaxPower, Power + amount);

        /// <summary>One tick of the power that comes with time.</summary>
        internal void ChargePower()
        {
            _charge = Power < Data.MaxPower ? _charge + Data.PowerPerSecond : 0;
            AddPower(_charge / CombatClock.TicksPerSecond);
            _charge %= CombatClock.TicksPerSecond;
        }

        internal void LoseHealth(int amount) => Health = Math.Max(0, Health - amount);
    }
}
