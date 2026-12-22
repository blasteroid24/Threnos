using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>One move, exactly as its data file describes it. Distances are in millimeters.</summary>
    public sealed class MoveData
    {
        public MoveData(
            string id, string name, FighterButtons button, MoveDirection direction, IReadOnlyList<string> chainsTo,
            MoveFrames frames, MoveHit hit, int advance,
            int cost = 0, MoveEffect effect = MoveEffect.None, int damagePerMark = 0)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A move needs an id.", nameof(id));
            if (!IsOneAttack(button))
                throw new ArgumentException($"Move '{id}' needs one attack button, not {button}.", nameof(button));
            if (frames.Active < 1) throw new ArgumentException($"Move '{id}' has no active frames.", nameof(frames));
            if (advance < 0) throw new ArgumentOutOfRangeException(nameof(advance), advance, $"Move '{id}'.");
            if (cost < 0) throw new ArgumentOutOfRangeException(nameof(cost), cost, $"Move '{id}'.");
            if (damagePerMark < 0)
                throw new ArgumentOutOfRangeException(nameof(damagePerMark), damagePerMark, $"Move '{id}'.");

            Id = id;
            Name = name;
            Button = button;
            Direction = direction;
            ChainsTo = chainsTo ?? Array.Empty<string>();
            Frames = frames;
            Hit = hit;
            Advance = advance;
            Cost = cost;
            Effect = effect;
            DamagePerMark = damagePerMark;
        }

        public string Id { get; }
        public string Name { get; }
        public FighterButtons Button { get; }
        public MoveDirection Direction { get; }

        /// <summary>Ids of the moves that can follow this one early. The next press picks one of them.</summary>
        public IReadOnlyList<string> ChainsTo { get; }

        public MoveFrames Frames { get; }
        public MoveHit Hit { get; }

        /// <summary>How far the fighter steps in during startup.</summary>
        public int Advance { get; }

        /// <summary>Power spent when the move starts. A special is a move that costs power.</summary>
        public int Cost { get; }

        public bool IsSpecial => Cost > 0;
        public MoveEffect Effect { get; }

        /// <summary>For <see cref="MoveEffect.Detonate"/>: damage for each mark set off.</summary>
        public int DamagePerMark { get; }

        /// <summary>The step for one startup frame. The steps always add up to exactly <see cref="Advance"/>.</summary>
        public int AdvanceOnFrame(int frame)
        {
            if (Frames.Startup == 0 || frame > Frames.Startup) return 0;
            return Advance * frame / Frames.Startup - Advance * (frame - 1) / Frames.Startup;
        }

        private static bool IsOneAttack(FighterButtons button) =>
            (button & FighterButtons.Attacks) == button && button != 0 && (button & (button - 1)) == 0;
    }
}
