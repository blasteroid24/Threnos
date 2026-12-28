using System;
using System.Collections.Generic;

namespace Threnos.Combat
{
    /// <summary>
    /// The rows of strikes the opponent has seen the player do, like jab, jab, kick. It counts how often the same one came,
    /// and every other row takes one off again. It only knows what was really struck, as late as the opponent sees it, and
    /// never the player's buttons.
    /// </summary>
    internal sealed class RowMemory
    {
        /// <summary>One strike alone can be the start of many rows, so it says nothing about them.</summary>
        private const int LeastInCommon = 2;

        /// <summary>So that a player who starts to vary is soon believed.</summary>
        private const int MostTimes = 4;

        /// <summary>The row the player is in the middle of.</summary>
        private readonly List<MoveData> _now = new List<MoveData>();

        /// <summary>The one that keeps coming back.</summary>
        private readonly List<MoveData> _last = new List<MoveData>();
        private int _times;
        private int _attacksSeen;

        /// <summary>How often that row was seen, less the other rows since.</summary>
        public int Times => _times;

        /// <summary>How far away the player can be and still hit with one of its strikes.</summary>
        public int Reach
        {
            get
            {
                var reach = 0;
                for (var i = 0; i < _last.Count; i++) reach = Math.Max(reach, _last[i].Hit.Box.Reach + _last[i].Advance);
                return reach;
            }
        }

        /// <summary>For a new match.</summary>
        public void Forget(FighterData player)
        {
            _last.Clear();
            _times = 0;
            var moves = player.Moves.Count;
            if (_now.Capacity < moves) _now.Capacity = moves;
            if (_last.Capacity < moves) _last.Capacity = moves;
            StartRound();
        }

        /// <summary>What the player did in the last round is still known.</summary>
        public void StartRound()
        {
            _now.Clear();
            _attacksSeen = 0;
        }

        /// <summary>Call once per tick.</summary>
        /// <param name="move">What the player was seen striking with, or null.</param>
        /// <param name="attacks">How many strikes the player had started by then in this round.</param>
        public void See(MoveData move, int attacks)
        {
            if (move == null)
            {
                Finish();
                return;
            }

            if (attacks == _attacksSeen) return;

            _attacksSeen = attacks;
            // No row has the same strike twice, so the lists never grow beyond the fighter's moves.
            if (_now.Count > 0 && (!Leads(_now[_now.Count - 1], move) || _now.Contains(move))) Finish();
            _now.Add(move);
        }

        /// <summary>Whether more of it comes after this strike of it.</summary>
        public bool GoesOnAfter(MoveData move)
        {
            var place = _last.IndexOf(move);
            return place >= 0 && place < _last.Count - 1;
        }

        public bool Has(MoveData move) => _last.Contains(move);

        public bool EndsWith(MoveData move) => _last.Count > 0 && _last[_last.Count - 1] == move;

        internal void SaveOrRestore(SavedMoment moment, FighterData player)
        {
            moment.Keep(_now, player, nameof(_now));
            moment.Keep(_last, player, nameof(_last));
            _times = moment.Keep(_times, nameof(_times));
            _attacksSeen = moment.Keep(_attacksSeen, nameof(_attacksSeen));
        }

        /// <summary>Hits, guards and misses cut a row short, so a piece of it is still the same habit.</summary>
        private void Finish()
        {
            if (_now.Count == 0) return;

            if (IsPartOf(_now, _last) || IsPartOf(_last, _now))
            {
                if (_now.Count >= LeastInCommon || _last.Count == 1) _times = Math.Min(MostTimes, _times + 1);
                if (_now.Count > _last.Count) Remember();
            }
            else if (--_times <= 0)
            {
                Remember();
                _times = 1;
            }

            _now.Clear();
        }

        private static bool IsPartOf(List<MoveData> piece, List<MoveData> whole)
        {
            var start = piece.Count > 0 ? whole.IndexOf(piece[0]) : -1;
            if (start < 0 || start + piece.Count > whole.Count) return false;
            for (var i = 1; i < piece.Count; i++)
                if (whole[start + i] != piece[i]) return false;
            return true;
        }

        private void Remember()
        {
            _last.Clear();
            for (var i = 0; i < _now.Count; i++) _last.Add(_now[i]);
        }

        private static bool Leads(MoveData from, MoveData to)
        {
            for (var i = 0; i < from.ChainsTo.Count; i++)
                if (from.ChainsTo[i] == to.Id) return true;
            return false;
        }
    }
}
