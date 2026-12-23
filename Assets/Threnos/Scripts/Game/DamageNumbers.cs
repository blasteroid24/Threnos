using Threnos.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Threnos.Game
{
    /// <summary>Numbers that rise from where a hit landed. A fixed set of labels is reused.</summary>
    internal sealed class DamageNumbers
    {
        private const int PoolSize = 8;
        private const int LifeTicks = 45;
        private const int FadeTicks = 15;
        private const float RiseMeters = 0.35f;
        private const float SeriesSideMeters = 0.42f;

        /// <summary>How large a number is drawn: more for a harder hit, and larger still for a moment.</summary>
        private const float LeastSize = 0.8f;
        private const float SizePerHitStop = 0.06f;
        private const float MostSize = 1.9f;
        private const float PopSize = 0.5f;
        private const int PopTicks = 7;

        private readonly Entry[] _entries = new Entry[PoolSize];
        private int _next;

        public DamageNumbers(VisualElement layer)
        {
            for (var i = 0; i < PoolSize; i++)
            {
                var label = new Label { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
                label.AddToClassList("damage-number");
                label.style.display = DisplayStyle.None;
                layer.Add(label);
                _entries[i].Label = label;
            }
        }

        public void Reset()
        {
            for (var i = 0; i < PoolSize; i++) Hide(ref _entries[i]);
        }

        /// <summary>Shows every digit once, because each letter is prepared the first time it is drawn.</summary>
        public void Rehearse()
        {
            _entries[0].Label.text = "0123456789";
            _entries[0].Label.style.display = DisplayStyle.Flex;
        }

        public void Tick(Fight fight, Camera camera)
        {
            for (var i = 0; i < PoolSize; i++)
            {
                if (_entries[i].TicksLeft == 0) continue;

                _entries[i].TicksLeft--;
                if (_entries[i].TicksLeft == 0) Hide(ref _entries[i]);
            }

            for (var i = 0; i < fight.Events.Count; i++)
            {
                var combatEvent = fight.Events[i];
                if (combatEvent.Damage > 0) Add(combatEvent, fight.HitStop, camera);
            }
        }

        public void Place(Camera camera)
        {
            for (var i = 0; i < PoolSize; i++)
            {
                ref var entry = ref _entries[i];
                if (entry.TicksLeft == 0) continue;

                var age = 1f - entry.TicksLeft / (float)LifeTicks;
                var world = entry.Origin + Vector3.up * (RiseMeters * (1f - (1f - age) * (1f - age)));
                var position = RuntimePanelUtils.CameraTransformWorldToPanel(entry.Label.panel, world, camera);
                entry.Label.style.translate = new Translate(position.x, position.y);
                var pop = Mathf.Clamp01(1f - (LifeTicks - entry.TicksLeft) / (float)PopTicks);
                var size = entry.Size * (1f + PopSize * pop * pop);
                entry.Label.style.scale = new Scale(new Vector3(size, size, 1f));
                entry.Label.style.opacity = Mathf.Min(1f, entry.TicksLeft / (float)FadeTicks);
            }
        }

        private void Add(in CombatEvent combatEvent, int hitStop, Camera camera)
        {
            ref var entry = ref _entries[_next];
            _next = (_next + 1) % PoolSize;

            entry.Origin = PlaceFor(combatEvent, camera);
            entry.TicksLeft = LifeTicks;
            entry.Size = Mathf.Min(MostSize, LeastSize + SizePerHitStop * hitStop);
            entry.Label.text = NumberText.For(combatEvent.Damage);
            entry.Label.style.display = DisplayStyle.Flex;
        }

        /// <summary>
        /// Hits in a series come faster than numbers fade, so each gets its own spot: beside its mark, left and
        /// right in turn.
        /// </summary>
        private static Vector3 PlaceFor(in CombatEvent combatEvent, Camera camera)
        {
            var target = combatEvent.By.Opponent;
            var isMark = combatEvent.Kind == CombatEventKind.MarkBurst;
            if (isMark || combatEvent.Kind == CombatEventKind.FinisherStrike)
            {
                var mark = isMark ? target.Marks : combatEvent.Index % FighterState.MostMarks;
                var side = (combatEvent.Index & 1) == 0 ? SeriesSideMeters : -SeriesSideMeters;
                return MarkPoints.World(target, mark, HitEffects.TowardCamera(target, camera)) +
                    camera.transform.right * side;
            }

            var box = combatEvent.Move.Hit.Box;
            var height = (box.Bottom + box.Top) * 0.5f * GroundSpace.MetersPerUnit;
            return GroundSpace.ToWorld(target.Position) + Vector3.up * (height + 0.15f);
        }

        private static void Hide(ref Entry entry)
        {
            entry.TicksLeft = 0;
            entry.Label.style.display = DisplayStyle.None;
        }

        private struct Entry
        {
            public Label Label;
            public Vector3 Origin;
            public float Size;
            public int TicksLeft;
        }
    }
}
