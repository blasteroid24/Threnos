using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Threnos.Combat;

namespace Threnos.Tests
{
    /// <summary>
    /// Finds every field in combat that can change, changes it, and checks that saving notices and restoring puts it back. So nobody has to
    /// remember a list: a new field that is not saved fails here by itself.
    /// </summary>
    public sealed class SavedMomentTests
    {
        private const BindingFlags AllOfAnObject =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        /// <summary>Loaded from the files and never changed. Only which one a field points to can change.</summary>
        private static readonly HashSet<Type> LoadedOnce = new HashSet<Type>
        {
            typeof(FighterData), typeof(MoveData), typeof(MindData), typeof(HabitsData), typeof(BombData), typeof(AttackString),
        };

        private static readonly Dictionary<string, string> NotSaved = new Dictionary<string, string>
        {
            { "Fight._events", "They only tell what the last played tick did. Going back clears them." },
            { "FighterState.Opponent", "Set once, when the fight is made." },
            { "FighterState.FramesUnseen", "Only for the picture. It tells what was shown on this device." },
            { "Match.PhaseTicksUnseen", "Only for the picture. It tells what was shown on this device." },
            { "CommandReader._moves", "Filled once, from the fighter's file." },
        };

        private readonly HashSet<object> _visited = new HashSet<object>();
        private readonly HashSet<string> _leftOut = new HashSet<string>();
        private readonly List<Slot> _slots = new List<Slot>();
        private object[] _loaded;

        // Together these wear stone, throw rocks and bombs, store strikes and leave marks.
        [TestCase("oriel-dace", "bako-thorne")]
        [TestCase("bako-thorne", "oriel-dace")]
        [TestCase("vesper-lune", "tamsin-rook")]
        [TestCase("marrow-quill", "isolde-kray")]
        public void EveryFieldThatCanChange_IsSavedAndRestored(string fighterFile, string opponentFile)
        {
            var fighter = SixFighters.Load(fighterFile);
            var opponent = SixFighters.Load(opponentFile);
            var mind = SixFighters.LoadMind(opponentFile);
            _visited.Clear();
            _leftOut.Clear();
            _slots.Clear();
            _loaded = fighter.Moves.Concat(opponent.Moves).Concat<object>(mind.Habits.Attacks).ToArray();

            var match = new Match(fighter, opponent, new OpponentMind(mind, seed: 3));
            var presses = new RandomPresses(fighter, seed: 4);
            for (var tick = 0; tick < 900; tick++) match.Tick(presses.Next());
            Walk(match);

            var saved = new SavedMoment();
            var changed = new SavedMoment();
            match.Save(saved);
            var checksum = saved.ComputeChecksum();
            var forgotten = new List<string>();
            foreach (var slot in _slots)
            {
                var before = slot.Get();
                SaveWithAnotherValue(match, slot, before, changed);
                if (changed.ComputeChecksum() == checksum) forgotten.Add($"{slot.Name} is not saved.");

                match.Restore(saved);
                if (!SameValue(slot.Get(), before)) forgotten.Add($"{slot.Name} is not restored.");
                slot.Set(before);
            }

            Assert.That(forgotten.Distinct(), Is.Empty,
                "Add these to SaveOrRestore of their class, or online matches will come apart.");
            Assert.That(_leftOut, Is.EquivalentTo(NotSaved.Keys), "The list of what is not saved is out of date.");
            Assert.That(_slots.Count, Is.GreaterThan(300), "It hardly looked at anything.");
        }

        /// <summary>What is not part of a match cannot be saved with it, and two matches at once would disturb each other.</summary>
        [Test]
        public void Combat_KeepsNothingOutsideAMatch()
        {
            var statics = typeof(Match).Assembly.GetTypes()
                .Where(type => !type.IsDefined(typeof(CompilerGeneratedAttribute), false))
                .SelectMany(type => type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                .Where(field => !field.IsLiteral && !field.IsInitOnly)
                .Select(field => $"{field.DeclaringType.Name}.{field.Name}");
            Assert.That(statics, Is.Empty);
        }

        [Test]
        public void Restore_ClearsTheEvents()
        {
            var match = TwoPeople();
            var start = new SavedMoment();
            match.Save(start);
            while (match.Fight.Events.Count == 0) match.Tick(new FighterInput(FighterButtons.Light, FighterButtons.Light), default);
            match.Restore(start);
            Assert.That(match.Fight.Events, Is.Empty);
            Assert.That(match.PhaseTick, Is.Zero);
        }

        [Test]
        public void Restore_RefusesAMomentOfAnotherKindOfMatch()
        {
            var fighter = SixFighters.Load("marrow-quill");
            var againstEcho = new SavedMoment();
            new Match(fighter, fighter, new OpponentMind(SixFighters.LoadMind(), 1)).Save(againstEcho);
            var betweenPeople = new SavedMoment();
            TwoPeople().Save(betweenPeople);

            Assert.Throws<InvalidOperationException>(() => TwoPeople().Restore(againstEcho));
            Assert.Throws<InvalidOperationException>(
                () => new Match(fighter, fighter, new OpponentMind(SixFighters.LoadMind(), 1)).Restore(betweenPeople));
            Assert.Throws<InvalidOperationException>(() => TwoPeople().Restore(new SavedMoment()));
        }

        [Test]
        public void FirstDifference_SaysInWordsWhatDiffers()
        {
            var match = TwoPeople();
            var (before, after) = (new SavedMoment(withNames: true), new SavedMoment());
            match.Save(before);
            match.Save(after);
            Assert.That(before.FirstDifference(after), Is.Null);
            match.Fight.HurtFighter(5);
            match.Save(after);
            Assert.That(before.FirstDifference(after), Is.EqualTo("First.Health: 300 and 295"));
        }

        /// <summary>Worked out by hand from the published rule, so it would be noticed if a device or a change counted differently.</summary>
        [Test]
        public void Checksum_IsTheSameOnEveryDevice()
        {
            var moment = new SavedMoment();
            moment.BeginSaving();
            moment.Keep(1, "one");
            moment.Keep(-2, "minus two");
            moment.End();
            Assert.That(moment.ComputeChecksum(), Is.EqualTo(343056369384386518ul));
        }

        [Test]
        public void MatchBetweenTwoPeople_NeedsThePressesOfBoth()
        {
            var match = TwoPeople();
            Assert.Throws<InvalidOperationException>(() => match.Tick(default));
            for (var i = 0; i < Match.IntroTicks; i++) match.Tick(default, default);
            var step = new FighterInput(FighterButtons.Forward, FighterButtons.None);
            match.Tick(step, step);
            Assert.That(match.Fight.Fighter.Action, Is.EqualTo(FighterAction.WalkForward));
            Assert.That(match.Fight.Opponent.Action, Is.EqualTo(FighterAction.WalkForward));
        }

        private static Match TwoPeople() => new Match(SixFighters.Load("marrow-quill"), SixFighters.Load("oriel-dace"));

        private void Walk(object thing)
        {
            if (!_visited.Add(thing)) return;

            for (var type = thing.GetType(); type != null && type != typeof(object); type = type.BaseType)
            {
                foreach (var field in type.GetFields(AllOfAnObject))
                {
                    var name = $"{type.Name}.{NameOf(field)}";
                    if (NotSaved.ContainsKey(name)) _leftOut.Add(name);
                    else Look(name, field.FieldType, field.IsInitOnly, () => field.GetValue(thing), value => field.SetValue(thing, value));
                }
            }
        }

        private void Look(string name, Type type, bool isFixed, Func<object> get, Action<object> set)
        {
            if (type.IsPrimitive || type.IsEnum)
            {
                if (!isFixed) _slots.Add(new Slot(name, type, get, set));
            }
            else if (type.IsValueType)
            {
                if (isFixed) return;

                foreach (var field in type.GetFields(AllOfAnObject))
                {
                    Look($"{name}.{NameOf(field)}", field.FieldType, false, () => field.GetValue(get()), value =>
                    {
                        var whole = get();
                        field.SetValue(whole, value);
                        set(whole);
                    });
                }
            }
            else if (LoadedOnce.Contains(type) || type == typeof(List<MoveData>))
            {
                if (!isFixed || type == typeof(List<MoveData>)) _slots.Add(new Slot(name, type, get, set));
            }
            else if (type.IsArray)
            {
                var array = (Array)get();
                for (var i = 0; i < array.Length; i++)
                {
                    var index = i;
                    Look(name, type.GetElementType(), false, () => array.GetValue(index), value => array.SetValue(value, index));
                }
            }
            else if (type.IsClass && type.Assembly == typeof(Match).Assembly)
            {
                if (get() != null) Walk(get());
            }
            else
            {
                Assert.Fail($"{name} is a {type.Name}. This test does not know how such a field changes, so teach it.");
            }
        }

        /// <summary>Moves are only valid in the fields of the fighter who has them, so it tries until one fits.</summary>
        private void SaveWithAnotherValue(Match match, Slot slot, object before, SavedMoment into)
        {
            foreach (var value in OtherValues(slot.Type, before))
            {
                slot.Set(value);
                try
                {
                    match.Save(into);
                    return;
                }
                catch (ArgumentException)
                {
                    // Not a move of this fighter.
                }
            }

            Assert.Fail($"Found no other value for {slot.Name}.");
        }

        private IEnumerable<object> OtherValues(Type type, object before)
        {
            if (type == typeof(bool)) yield return !(bool)before;
            else if (type.IsEnum) yield return Enum.ToObject(type, Convert.ToInt32(before) + 1);
            else if (type == typeof(uint)) yield return (uint)before ^ 1u;
            else if (type.IsPrimitive) yield return Convert.ChangeType(Convert.ToInt64(before) + 1, type);
            else if (type == typeof(List<MoveData>))
            {
                foreach (var move in _loaded.OfType<MoveData>()) yield return new List<MoveData>((List<MoveData>)before) { move };
            }
            else
            {
                if (before != null) yield return null;
                foreach (var other in _loaded.Where(other => type.IsInstanceOfType(other) && other != before)) yield return other;
            }
        }

        private static bool SameValue(object a, object b) =>
            a is List<MoveData> moves ? moves.SequenceEqual((List<MoveData>)b) : Equals(a, b);

        /// <summary>The compiler hides the field of a property behind a name like &lt;Health&gt;k__BackingField.</summary>
        private static string NameOf(FieldInfo field) =>
            field.Name[0] == '<' ? field.Name.Substring(1, field.Name.IndexOf('>') - 1) : field.Name;

        private sealed class Slot
        {
            public Slot(string name, Type type, Func<object> get, Action<object> set) => (Name, Type, Get, Set) = (name, type, get, set);

            public string Name { get; }
            public Type Type { get; }
            public Func<object> Get { get; }
            public Action<object> Set { get; }
        }
    }
}
