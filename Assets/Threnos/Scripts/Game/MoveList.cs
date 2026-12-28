using System;
using System.Collections.Generic;
using System.Linq;
using Threnos.Combat;

namespace Threnos.Game
{
    /// <summary>
    /// What a fighter can do, in words, made from the fighter's numbers. So it is never wrong when a move changes, and a new
    /// fighter has it at once. Only what no number says comes from the texts: "about" a move, and the notes.
    /// </summary>
    internal sealed class MoveList
    {
        /// <summary>What two lines on the page hold. Of what a move does, the rest is left out, so the most important comes first.</summary>
        public const int MostLetters = 44;

        /// <summary>What one line beside a special holds. A second one would push the buttons off a screen of 16:9.</summary>
        public const int MostLettersOfSpecial = 40;

        private const string Join = ". ";

        private readonly FighterData _fighter;
        private readonly Texts _texts;

        public MoveList(FighterData fighter, Texts texts)
        {
            _fighter = fighter;
            _texts = texts;
            Strikes = AllStrikes().Where(line => line != null).ToArray();
            Specials = fighter.Moves.Where(move => move.IsSpecial).Select(Special).ToArray();
            Notes = AllNotes().ToArray();
        }

        public IReadOnlyList<MoveLine> Strikes { get; }
        public IReadOnlyList<MoveLine> Specials { get; }

        /// <summary>What makes this fighter different, in a few sentences.</summary>
        public IReadOnlyList<string> Notes { get; }

        /// <summary>The same order for everybody, so whoever knows one fighter finds their way with the next.</summary>
        private IEnumerable<MoveLine> AllStrikes()
        {
            yield return new MoveLine("stick", "A D W", _texts["moves.stick"], _texts["moves.stick-text"]);
            yield return new MoveLine(
                "guard", "A", _texts["moves.hold-back"], _texts[_fighter.Store == null ? "moves.guard" : "moves.guard-stores"]);
            yield return Strike(FighterButtons.Light, MoveDirection.Any);
            yield return Strike(FighterButtons.Light, MoveDirection.Forward);
            yield return Strike(FighterButtons.Light, MoveDirection.Down);
            yield return Strike(FighterButtons.Heavy, MoveDirection.Any);
            yield return Strike(FighterButtons.Heavy, MoveDirection.Forward);
            yield return Strike(FighterButtons.Heavy, MoveDirection.Down);
            yield return Dash();
            yield return Strike(FighterButtons.Palm, MoveDirection.Any);
            yield return Strike(FighterButtons.Palm, MoveDirection.Forward);
            yield return Strike(FighterButtons.Palm, MoveDirection.Down);
        }

        /// <summary>Everything one button does with one direction, or null if that is nothing of its own.</summary>
        private MoveLine Strike(FighterButtons button, MoveDirection direction)
        {
            var started = _fighter.Moves.Where(
                move => !move.IsSpecial && move.Button == button && move.Direction == direction).ToArray();
            if (started.Length == 0) return null;

            var sentences = new Sentences();
            foreach (var move in started)
            {
                if (move.Effect == MoveEffect.Return) sentences.Must(_texts.With("moves.with-stored", "move", NameOf(move)));
                else if (move.Effect == MoveEffect.Burst) sentences.Must(_texts["moves.burst"]);
                else Tell(sentences, RowOf(move));
            }

            return new MoveLine(
                IconOf(button), KeysOf(button, direction), Held(direction, WordFor(button)), sentences.ToString());
        }

        private MoveLine Dash()
        {
            var attacks = _fighter.Moves.Where(move => !move.IsSpecial && move.Direction == MoveDirection.Dash).ToArray();
            if (attacks.Length == 0) return null;

            var sentences = new Sentences();
            foreach (var move in attacks)
                sentences.Must(_texts.With("moves.dash-attack", "button", WordFor(move.Button), "move", NameOf(move)));

            // Behind two of them nobody would know which one is meant.
            if (attacks.Length == 1) TellWhatItDoes(sentences, attacks[0]);
            return new MoveLine("dash", "D D", _texts["moves.dash"], sentences.ToString());
        }

        /// <summary>The move and what the same button makes of it when it is pressed again.</summary>
        private List<MoveData> RowOf(MoveData move)
        {
            var row = new List<MoveData>();
            for (var next = move; next != null && !row.Contains(next); next = NextInRow(next)) row.Add(next);
            return row;
        }

        private MoveData NextInRow(MoveData move) => move.ChainsTo.Select(_fighter.FindMove)
            .FirstOrDefault(next => next.Direction == MoveDirection.ChainOnly && next.Button == move.Button);

        private void Tell(Sentences sentences, List<MoveData> row)
        {
            if (row.Count > 2)
            {
                sentences.Must(_texts.With("moves.taps", "count", row.Count, "moves", string.Join(", ", row.Select(NameOf))));
            }
            else
            {
                sentences.Must(NameOf(row[0]));
                if (row.Count == 2)
                {
                    TellWhatItDoes(sentences, row[0]);
                    sentences.Must(_texts.With("moves.again", "move", NameOf(row[1])));
                }
            }

            TellWhatItDoes(sentences, row[row.Count - 1]);
        }

        private MoveLine Special(MoveData move)
        {
            var sentences = new Sentences(MostLettersOfSpecial);
            TellWhatItDoes(sentences, move);
            return new MoveLine(
                IconOf(move.Effect), KeysOf(move), NameOf(move).ToUpperInvariant(), sentences.ToString(),
                _texts.With("word.power", "cost", move.Cost), PressesOf(move));
        }

        /// <summary>The most important first: later ones may find no room.</summary>
        private void TellWhatItDoes(Sentences sentences, MoveData move)
        {
            var isThrownBehind = move.PullTo < 0;
            if (isThrownBehind) sentences.May(_texts["moves.throws-behind"]);
            var about = _texts.Find($"{_fighter.Id}.about.{move.Id}") ?? _texts.Find("effect." + move.Effect);
            if (about != null) sentences.May(Texts.Fill(about, "hits", move.Hits));

            // A throw says it already.
            if (move.Hit.Knockdown > 0 && !isThrownBehind && move.Effect != MoveEffect.Grab) sentences.May(_texts["moves.knocks-down"]);
            if (move.Hit.Launch > 0) sentences.May(_texts["moves.launches"]);
            if (move.Hit.Marks > 1) sentences.May(_texts.With("moves.leaves-marks", "marks", move.Hit.Marks));
        }

        private IEnumerable<string> AllNotes()
        {
            for (var number = 1; _texts.Find($"{_fighter.Id}.note.{number}") is { } note; number++)
            {
                note = Texts.Fill(note, "marks", FighterState.MostMarks);
                note = Texts.Fill(note, "markSeconds", FighterState.MarkTicks / CombatClock.TicksPerSecond);
                if (_fighter.Store != null) note = Texts.Fill(note, "storeSeconds", _fighter.Store.Ticks / CombatClock.TicksPerSecond);
                if (_fighter.Armor != null) note = Texts.Fill(note, "parts", _fighter.Armor.Parts);
                yield return note;
            }
        }

        private string NameOf(MoveData move) => _texts.NameOf(_fighter, move);

        /// <summary>The Palm button is not a palm for everybody.</summary>
        private string WordFor(FighterButtons button) =>
            (button == FighterButtons.Palm ? _texts.Find(_fighter.Id + ".palm") : null) ?? _texts["button." + button.ToString().ToLowerInvariant()];

        private string Held(MoveDirection direction, string button) => direction switch
        {
            MoveDirection.Forward => _texts.With("moves.held", "direction", _texts["moves.forward"], "button", button),
            MoveDirection.Down => _texts.With("moves.held", "direction", _texts["moves.down"], "button", button),
            _ => button,
        };

        private string PressesOf(MoveData move) => move.Direction switch
        {
            MoveDirection.Command => string.Join(", ", move.Command.Select(WordForPress)),
            MoveDirection.Any => _texts.With("moves.alone", "button", WordFor(move.Button)),
            _ => Held(move.Direction, WordFor(move.Button)),
        };

        private string WordForPress(FighterButtons press) => press switch
        {
            FighterButtons.Forward => _texts["moves.forward"],
            FighterButtons.Down => _texts["moves.down"],
            _ => WordFor(press),
        };

        /// <summary>A row of presses goes into two lines: "D J, D J".</summary>
        private static string KeysOf(MoveData move)
        {
            if (move.Direction != MoveDirection.Command) return KeysOf(move.Button, move.Direction);

            var half = (move.Command.Count + 1) / 2;
            return string.Join(" ", move.Command.Take(half).Select(KeyOf)) + "\n" + string.Join(" ", move.Command.Skip(half).Select(KeyOf));
        }

        private static string KeysOf(FighterButtons button, MoveDirection direction) => direction switch
        {
            MoveDirection.Forward => KeyOf(FighterButtons.Forward) + " " + KeyOf(button),
            MoveDirection.Down => KeyOf(FighterButtons.Down) + " " + KeyOf(button),
            _ => KeyOf(button),
        };

        private static string KeyOf(FighterButtons press) => press switch
        {
            FighterButtons.Forward => "D",
            FighterButtons.Back => "A",
            FighterButtons.Down => "S",
            FighterButtons.Light => "J",
            FighterButtons.Heavy => "K",
            FighterButtons.Palm => "L",
            FighterButtons.Special => "I",
            _ => throw new ArgumentOutOfRangeException(nameof(press), press, "No key of the move list belongs to it."),
        };

        private static string IconOf(FighterButtons button) => button.ToString().ToLowerInvariant();

        private static string IconOf(MoveEffect effect) => effect switch
        {
            MoveEffect.Finisher => "last-chord",
            MoveEffect.PassThrough => "needle-step",
            MoveEffect.Catch => "guard",
            _ => "resonance",
        };

        /// <summary>Sentences that have to be there, and sentences that are only there if they still find room. The first is always there.</summary>
        private sealed class Sentences
        {
            private readonly List<(string Text, bool Must)> _all = new List<(string, bool)>();
            private readonly int _most;

            public Sentences(int most = MostLetters) => _most = most;

            public void Must(string text) => _all.Add((text, true));

            public void May(string text) => _all.Add((text, false));

            public override string ToString()
            {
                var letters = _all.Where(sentence => sentence.Must).Sum(sentence => sentence.Text.Length + Join.Length) - Join.Length;
                var told = new List<string>();
                foreach (var (text, must) in _all)
                {
                    if (!must && told.Count > 0 && letters + Join.Length + text.Length > _most) continue;

                    if (!must) letters += Join.Length + text.Length;
                    told.Add(text);
                }

                return string.Join(Join, told);
            }
        }
    }
}
