using Threnos.Combat;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>The small panel that proves what combat is doing: health, move, phase, frame and damage.</summary>
    internal sealed class Readout
    {
        private const string None = "–";

        private readonly Label _health;
        private readonly Label _power;
        private readonly Label _move;
        private readonly Label _phase;
        private readonly Label _frame;
        private readonly Label _frameTotal;
        private readonly Label _hitMove;
        private readonly Label _hitFrame;
        private readonly Label _firstFrame;
        private readonly Label _combo;
        private readonly Label _comboDamage;
        private readonly Label _totalDamage;
        private readonly Label _speed;
        private readonly Label _framesPerSecond;
        private readonly Label _slowestFrame;
        private readonly FrameMeter _meter = new FrameMeter();

        public Readout(VisualElement root)
        {
            _health = root.Q<Label>("health-value");
            _power = root.Q<Label>("power-value");
            _move = root.Q<Label>("move");
            _phase = root.Q<Label>("phase");
            _frame = root.Q<Label>("frame");
            _frameTotal = root.Q<Label>("frame-total");
            _hitMove = root.Q<Label>("hit-move");
            _hitFrame = root.Q<Label>("hit-frame");
            _firstFrame = root.Q<Label>("hit-first-frame");
            _combo = root.Q<Label>("combo");
            _comboDamage = root.Q<Label>("combo-damage");
            _totalDamage = root.Q<Label>("total-damage");
            _speed = root.Q<Label>("speed");
            _framesPerSecond = root.Q<Label>("frames-per-second");
            _slowestFrame = root.Q<Label>("slowest-frame");
            Reset();
        }

        public void Reset()
        {
            _hitMove.text = None;
            _hitFrame.text = None;
            _firstFrame.text = None;
            _combo.text = NumberText.For(0);
            _comboDamage.text = NumberText.For(0);
        }

        public void ShowEvents(Fight fight)
        {
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var combatEvent = fight.Events[i];
                if (combatEvent.Kind != CombatEventKind.HitLanded || combatEvent.By != fight.Fighter) continue;

                _hitMove.text = combatEvent.Move.Name;
                _hitFrame.text = NumberText.For(combatEvent.Frame);
                _firstFrame.text = NumberText.For(combatEvent.Move.Frames.FirstActiveFrame);
            }

            // The last combo stays readable after it ends.
            if (fight.Opponent.ComboHits > 0)
            {
                _combo.text = NumberText.For(fight.Opponent.ComboHits);
                _comboDamage.text = NumberText.For(fight.Opponent.ComboDamage);
            }
        }

        public void Show(Fight fight, string speed)
        {
            var fighter = fight.Fighter;
            var move = fighter.Action == FighterAction.Attack ? fighter.Move : null;
            _health.text = NumberText.For(fighter.Health);
            _power.text = NumberText.For(fighter.Power);
            _move.text = move != null ? move.Name : NameOf(fighter.Action);
            _phase.text = move != null ? NameOf(move.Frames.PhaseAt(fighter.Frame)) : None;
            _frame.text = move != null ? NumberText.For(fighter.Frame) : None;
            _frameTotal.text = move != null ? NumberText.For(move.Frames.Total) : None;
            _totalDamage.text = NumberText.For(fight.Opponent.TotalDamage);
            _speed.text = speed;
        }

        public void CountFrame(float seconds)
        {
            if (!_meter.Add(seconds)) return;

            _framesPerSecond.text = NumberText.For(_meter.FramesPerSecond);
            _slowestFrame.text = NumberText.For(_meter.SlowestMilliseconds);
        }

        private static string NameOf(FighterAction action) => action switch
        {
            FighterAction.WalkForward => "Walk forward",
            FighterAction.WalkBack => "Walk back",
            FighterAction.Sidestep => "Sidestep",
            FighterAction.Guard => "Guard",
            FighterAction.Finisher => "Last Chord",
            FighterAction.HitStun => "Hit",
            FighterAction.Airborne => "Airborne",
            FighterAction.BlockStun => "Blocking",
            FighterAction.Caught => "Caught",
            FighterAction.Down => "Down",
            _ => "Idle",
        };

        private static string NameOf(MovePhase phase) => phase switch
        {
            MovePhase.Startup => "Startup",
            MovePhase.Active => "Active",
            _ => "Recovery",
        };
    }
}
