using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>One move, exactly as its data file describes it. Distances are in millimeters.</summary>
    public sealed class MoveData
    {
        /// <summary>How many rocks one move can throw.</summary>
        public const int MostRocks = 2;

        public MoveData(
            string id, string name, FighterButtons button, MoveDirection direction, IReadOnlyList<string> chainsTo,
            MoveFrames frames, MoveHit hit, int advance,
            int cost = 0, MoveEffect effect = MoveEffect.None, int damagePerMark = 0,
            IReadOnlyList<FighterButtons> command = null, int hits = 1, int hitGap = 0, int storeBonus = 0,
            int pullTo = 0, int returnTicks = 0, int flySpeed = 0, int advanceAfter = 0, Leap leap = default)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A move needs an id.", nameof(id));
            if (!IsOneAttack(button))
                throw new ArgumentException($"Move '{id}' needs one attack button, not {button}.", nameof(button));
            if (frames.Active < 1) throw new ArgumentException($"Move '{id}' has no active frames.", nameof(frames));
            if (advance < 0) throw new ArgumentOutOfRangeException(nameof(advance), advance, $"Move '{id}'.");
            if (cost < 0) throw new ArgumentOutOfRangeException(nameof(cost), cost, $"Move '{id}'.");
            if (damagePerMark < 0)
                throw new ArgumentOutOfRangeException(nameof(damagePerMark), damagePerMark, $"Move '{id}'.");

            if (storeBonus < 0) throw new ArgumentOutOfRangeException(nameof(storeBonus), storeBonus, $"Move '{id}'.");
            if (hits < 1) throw new ArgumentOutOfRangeException(nameof(hits), hits, $"Move '{id}'.");
            if (hits > 1 && (hitGap < 1 || (hits - 1) * hitGap >= frames.Active))
                throw new ArgumentException($"Move '{id}' has no time for {hits} hits.", nameof(hitGap));

            if (hit.Launch > 0 && hit.Knockdown > 0)
                throw new ArgumentException($"Move '{id}' cannot launch and throw down with the same hit.", nameof(hit));

            if (advanceAfter < 0 || (advanceAfter > 0 && advanceAfter >= frames.Startup))
                throw new ArgumentOutOfRangeException(
                    nameof(advanceAfter), advanceAfter, $"Move '{id}' has to step in before it hits.");
            if (leap.Lands > frames.Total)
                throw new ArgumentException($"Move '{id}' ends before its leap does.", nameof(leap));

            if (returnTicks < 0 || returnTicks > frames.Recovery)
                throw new ArgumentOutOfRangeException(
                    nameof(returnTicks), returnTicks, $"What move '{id}' throws has to be back before the move ends.");

            if (flySpeed < 0) throw new ArgumentOutOfRangeException(nameof(flySpeed), flySpeed, $"Move '{id}'.");
            if (effect is MoveEffect.Rocks or MoveEffect.Toss != flySpeed > 0)
                throw new ArgumentException($"Move '{id}' needs a speed for what it throws, and only a move that throws has one.", nameof(flySpeed));
            if (effect == MoveEffect.Rocks && hits > MostRocks)
                throw new ArgumentOutOfRangeException(nameof(hits), hits, $"Move '{id}' throws too many rocks.");
            if (effect == MoveEffect.Grab && hit.Knockdown == 0)
                throw new ArgumentException($"Move '{id}' has to throw down whoever it grabs.", nameof(hit));

            Command = command ?? Array.Empty<FighterButtons>();
            if (direction == MoveDirection.Command != IsCommandFor(button))
                throw new ArgumentException(
                    $"Move '{id}' needs a command of single presses that ends with {button}, if its direction is Command.",
                    nameof(command));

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
            Hits = hits;
            HitGap = hitGap;
            StoreBonus = storeBonus;
            PullTo = pullTo;
            ReturnTicks = returnTicks;
            FlySpeed = flySpeed;
            AdvanceAfter = advanceAfter;
            Leap = leap;
        }

        public string Id { get; }
        public string Name { get; }
        public FighterButtons Button { get; }
        public MoveDirection Direction { get; }

        /// <summary>The presses that start this move, one after another. Empty unless its direction is Command.</summary>
        public IReadOnlyList<FighterButtons> Command { get; }

        /// <summary>Ids of the moves that can follow this one early. The next press picks one of them.</summary>
        public IReadOnlyList<string> ChainsTo { get; }

        public MoveFrames Frames { get; }
        public MoveHit Hit { get; }

        /// <summary>How far the fighter steps or flies in during startup.</summary>
        public int Advance { get; }

        /// <summary>The frames at the start on which the fighter still gathers and does not step in.</summary>
        public int AdvanceAfter { get; }

        /// <summary>When the fighter's own feet leave the floor, and how high. Empty for most moves.</summary>
        public Leap Leap { get; }

        /// <summary>Power spent when the move starts. A special is a move that costs power.</summary>
        public int Cost { get; }

        public bool IsSpecial => Cost > 0;
        public MoveEffect Effect { get; }

        /// <summary>For <see cref="MoveEffect.Detonate"/>: damage for each mark set off.</summary>
        public int DamagePerMark { get; }

        /// <summary>How often one use of it can hit.</summary>
        public int Hits { get; }

        /// <summary>Ticks between two of its hits.</summary>
        public int HitGap { get; }

        /// <summary>For <see cref="MoveEffect.Catch"/>: what it adds to the strike it stores.</summary>
        public int StoreBonus { get; }

        /// <summary>How far from the fighter a clean hit brings the target, instead of pushing it away. Below 0 is behind the
        /// fighter: the target is thrown over to the other side. 0 means it does not pull.</summary>
        public int PullTo { get; }

        /// <summary>How long what it throws takes to fly home after its last active frame, if it met nobody on the way out.
        /// It can still hit on the way back. 0 means it does not come back like that.</summary>
        public int ReturnTicks { get; }

        /// <summary>For <see cref="MoveEffect.Rocks"/> and <see cref="MoveEffect.Toss"/>: millimeters a tick.</summary>
        public int FlySpeed { get; }

        /// <summary>Whether it is a plain strike of hand or foot: no special, no grab, and nothing that hits nobody.</summary>
        public bool IsStrike => !IsSpecial && Effect is not (MoveEffect.Grab or MoveEffect.Toss or MoveEffect.Burst);

        /// <summary>Whether the fighter's own body never hits anybody with it.</summary>
        public bool IsHarmless => Effect is MoveEffect.Catch or MoveEffect.Rocks or MoveEffect.Toss or MoveEffect.Burst;

        /// <summary>Whether it is only there while the fighter has something out for it: a stored strike, or a bomb.</summary>
        internal bool NeedsSomethingOut => Effect is MoveEffect.Return or MoveEffect.Burst;

        /// <summary>
        /// Whether this move, while it is active, catches <paramref name="strike"/>. A strike that stays below its box goes under
        /// it, and a finisher and a grab go through.
        /// </summary>
        public bool Catches(MoveData strike) => Effect == MoveEffect.Catch && strike.Effect is not (MoveEffect.Finisher or MoveEffect.Grab) &&
            strike.Hit.Box.Top > Hit.Box.Bottom;

        /// <summary>The step for one startup frame. The steps always add up to exactly <see cref="Advance"/>.</summary>
        public int AdvanceOnFrame(int frame)
        {
            if (Frames.Startup == 0 || frame > Frames.Startup) return 0;
            return AdvanceUpTo(frame) - AdvanceUpTo(frame - 1);
        }

        /// <summary>All the steps up to and with this startup frame.</summary>
        internal int AdvanceUpTo(int frame) =>
            Frames.Startup == 0
                ? 0
                : Advance * Math.Max(0, Math.Min(frame, Frames.Startup) - AdvanceAfter) / (Frames.Startup - AdvanceAfter);

        /// <summary>The rock it throws on this frame, counted from 0, or -1.</summary>
        internal int RockOn(int frame)
        {
            if (Effect != MoveEffect.Rocks || frame < Frames.FirstActiveFrame) return -1;

            var late = frame - Frames.FirstActiveFrame;
            if (HitGap == 0) return late == 0 ? 0 : -1;
            return late % HitGap == 0 && late / HitGap < Hits ? late / HitGap : -1;
        }

        /// <summary>Whether one of the presses before the last can itself be what started <paramref name="move"/>.</summary>
        internal bool CommandPasses(MoveData move)
        {
            for (var i = 0; i < Command.Count - 1; i++)
            {
                if (Command[i] == move.Button) return true;
            }

            return false;
        }

        private bool IsCommandFor(FighterButtons button)
        {
            foreach (var press in Command)
            {
                if (!IsOne(press, FighterButtons.Attacks | FighterButtons.Directions)) return false;
            }

            return Command.Count > 1 && Command[Command.Count - 1] == button;
        }

        private static bool IsOneAttack(FighterButtons button) => IsOne(button, FighterButtons.Attacks);

        private static bool IsOne(FighterButtons button, FighterButtons of) =>
            (button & of) == button && button != 0 && (button & (button - 1)) == 0;
    }
}
