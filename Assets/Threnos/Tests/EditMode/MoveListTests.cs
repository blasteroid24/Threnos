using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;

namespace Threnos.Tests
{
    /// <summary>The move list says what the numbers say, for everybody and without a line written by hand.</summary>
    public sealed class MoveListTests
    {
        private static readonly string[] Files = SixFighters.Load().Select(fighter => fighter.Id).ToArray();

        private Texts _texts;

        [SetUp]
        public void Load() => _texts = EnglishTexts.Load();

        [Test]
        public void MarrowsList_ReadsLikeThis()
        {
            var list = ListOf("marrow-quill");
            Assert.That(list.Strikes.Select(line => (line.Icon, line.Keys, line.Name, line.Text)), Is.EqualTo(new[]
            {
                ("stick", "A D W", "Stick", "Walk. Flick twice to dash, up to sidestep"),
                ("guard", "A", "Hold back", "Blocks any hit"),
                ("light", "J", "Light", "3 taps: Jab, Cross, Elbow"),
                ("heavy", "K", "Heavy", "Spinning back kick. Again: Hurricane kick"),
                ("heavy", "D K", "Forward + Heavy", "Knee"),
                ("heavy", "S K", "Down + Heavy", "Low kick. Again: Tail kick"),
                ("dash", "D D", "Dash, then...", "Heavy: Flying kick. Palm: Falling bell"),
                ("palm", "L", "Palm", "3 taps: Uppercut, Rising elbow, Sky uppercut"),
                ("palm", "D L", "Forward + Palm", "Twin palm. Leaves 2 marks"),
                ("palm", "S L", "Down + Palm", "Leg sweep. Knocks down"),
            }));
            Assert.That(list.Specials.Select(line => (line.Icon, line.Keys, line.Name, line.Cost, line.Presses, line.Text)), Is.EqualTo(new[]
            {
                ("needle-step", "D J\nD J", "NEEDLE STEP", "25 POWER", "Forward, Light, Forward, Light", "Dash through. Leaves 2 marks"),
                ("resonance", "S J\nS J", "RESONANCE", "50 POWER", "Down, Light, Down, Light", "Bursts every mark, from anywhere"),
                ("last-chord", "I", "LAST CHORD", "100 POWER", "Special button", "The finisher. Needs full power"),
            }));
        }

        [TestCase("vesper-lune", "Hold back", "Blocks any hit, and stores it")]
        [TestCase("vesper-lune", "Palm", "Open palm. With a stored hit: Answer")]
        [TestCase("tamsin-rook", "Chain", "Cast. Pulls them in, comes back")]
        [TestCase("tamsin-rook", "Down + Chain", "Low lash. Reaches far. Knocks down")]
        [TestCase("isolde-kray", "Forward + Heavy", "Crane kick. Throws them up")]
        [TestCase("isolde-kray", "Forward + Magnet", "Rising knee. Keeps them in the air")]
        [TestCase("bako-thorne", "Grab", "Slam. Cannot be guarded")]
        [TestCase("bako-thorne", "Forward + Grab", "Over the shoulder. Throws them behind you")]
        [TestCase("bako-thorne", "Heavy", "Boot. Again: Stomp. Knocks down")]
        [TestCase("oriel-dace", "Palm", "Paper Bomb. Again: burst it at once")]
        [TestCase("oriel-dace", "Dash, then...", "Heavy: Leaping kick. Knocks down")]
        public void WhatIsSpecialAboutAStrike_IsSaid(string file, string name, string text) =>
            Assert.That(ListOf(file).Strikes.Single(line => line.Name == name).Text, Is.EqualTo(text));

        [TestCase("isolde-kray", "DEAD DROP", "Both boots, from above. Throws them up")]
        [TestCase("isolde-kray", "RAILSHOT", "Knee first, through them. Knocks down")]
        [TestCase("vesper-lune", "STILL WATER", "Catches a hit and stores it. Low kicks go under")]
        [TestCase("vesper-lune", "GROUND TOLL", "Hits all around. Knocks down")]
        public void WhatASpecialDoes_StaysShort_ButIsNeverLeftOut(string file, string name, string text) =>
            Assert.That(ListOf(file).Specials.Single(line => line.Name == name).Text, Is.EqualTo(text));

        [TestCaseSource(nameof(Files))]
        public void EveryMove_StandsBesideTheButtonsThatBringIt(string file)
        {
            var fighter = SixFighters.Load(file);
            var list = new MoveList(fighter, _texts);
            var waiting = new Queue<(MoveData Move, string Line)>(
                fighter.Moves.Where(move => !move.IsSpecial && move.Direction != MoveDirection.ChainOnly).Select(move => (move, LineOf(fighter, move))));
            var seen = new HashSet<MoveData>();
            while (waiting.Count > 0)
            {
                var (move, name) = waiting.Dequeue();
                if (!seen.Add(move)) continue;

                var text = list.Strikes.Single(line => line.Name == name).Text;
                // The burst has words of its own: nobody presses for a second move there.
                Assert.That(text, Does.Contain(move.Effect == MoveEffect.Burst ? _texts["moves.burst"] : _texts.NameOf(fighter, move)), move.Id);
                foreach (var next in move.ChainsTo.Select(fighter.FindMove).Where(next => next.Direction == MoveDirection.ChainOnly))
                    waiting.Enqueue((next, name));
            }

            Assert.That(seen, Is.EquivalentTo(fighter.Moves.Where(move => !move.IsSpecial)));
            Assert.That(list.Specials.Select(line => line.Name), Is.EqualTo(
                fighter.Moves.Where(move => move.IsSpecial).Select(move => _texts.NameOf(fighter, move).ToUpperInvariant())));
        }

        /// <summary>A special that throws down says so, and the shield only stands beside what catches a hit.</summary>
        [TestCaseSource(nameof(Files))]
        public void ASpecial_SaysWhatItDoes(string file)
        {
            var fighter = SixFighters.Load(file);
            var specials = fighter.Moves.Where(move => move.IsSpecial).ToArray();
            var lines = new MoveList(fighter, _texts).Specials;
            for (var i = 0; i < specials.Length; i++)
            {
                Assert.That(lines[i].Text, Is.Not.Empty, specials[i].Id);
                Assert.That(lines[i].Icon == "guard", Is.EqualTo(specials[i].Effect == MoveEffect.Catch), specials[i].Id);
                var fallSaid = lines[i].Text.Contains(_texts["moves.knocks-down"]) || lines[i].Text.Contains(_texts["moves.throws-behind"]);
                Assert.That(fallSaid, Is.EqualTo(specials[i].Hit.Knockdown > 0), specials[i].Id);
            }
        }

        [Test]
        public void ANewNumber_ChangesTheList()
        {
            var json = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.TextAsset>("Assets/Threnos/Data/vesper-lune.json").text;
            Assert.That(json, Does.Contain("\"cost\": 50").And.Contain("\"ticks\": 300"));
            var changed = new MoveList(FighterFile.Parse(json.Replace("\"cost\": 50", "\"cost\": 60").Replace("\"ticks\": 300", "\"ticks\": 420")), _texts);
            Assert.That(changed.Specials[1].Cost, Is.EqualTo("60 POWER"));
            Assert.That(changed.Notes[0], Does.Contain("7 seconds"));
        }

        /// <summary>Everything a new fighter needs in the table, besides the moves.</summary>
        [TestCaseSource(nameof(Files))]
        public void EveryFighter_HasANameALineAndANote_WithEveryValueFilledIn(string file)
        {
            var fighter = SixFighters.Load(file);
            var list = new MoveList(fighter, _texts);
            Assert.That(_texts.NameOf(fighter), Is.Not.Empty);
            Assert.That(_texts[file + ".style"], Is.Not.Empty);
            Assert.That(list.Notes, Is.Not.Empty);
            var all = list.Strikes.Concat(list.Specials).Select(line => line.Text + line.Name + line.Cost + line.Presses).Concat(list.Notes);
            Assert.That(all.Where(text => text.Contains('{') || text.Contains('}')), Is.Empty);

            // Nothing in the table speaks of a move that is gone.
            var moves = _texts.Keys.Where(key => key.StartsWith(file + ".move.") || key.StartsWith(file + ".about."))
                .Select(key => key.Substring(key.LastIndexOf('.') + 1));
            Assert.That(moves.Where(move => fighter.FindMove(move) == null), Is.Empty);
        }

        private MoveList ListOf(string file) => new MoveList(SixFighters.Load(file), _texts);

        private string LineOf(FighterData fighter, MoveData move)
        {
            if (move.Direction == MoveDirection.Dash) return "Dash, then...";

            var button = move.Button == FighterButtons.Palm ? _texts.Find(fighter.Id + ".palm") ?? "Palm" : move.Button.ToString();
            return move.Direction == MoveDirection.Any ? button : $"{move.Direction} + {button}";
        }
    }
}
