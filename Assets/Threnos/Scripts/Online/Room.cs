using System;
using Threnos.Combat;

namespace Threnos.Online
{
    /// <summary>
    /// Two people who met by a code: what both have chosen, whether they are ready, and their matches one after the other. Both devices
    /// have one of these and call <see cref="Pass"/> 60 times a second. Nothing is asked for again: both say all the time what they are
    /// doing, so a lost packet only makes it a little later. Who opened the room decides when a match begins and what is in it.
    /// </summary>
    public sealed class Room
    {
        /// <summary>Raise it when the packets or the rules in the code change. Otherwise two versions could meet and disagree.</summary>
        public const int Protocol = 6;

        /// <summary>Half a minute without a word during a match. The line may be mended in that time, and then it goes on.</summary>
        public const int TicksUntilLost = 30 * CombatClock.TicksPerSecond;

        /// <summary>Three minutes when nobody fights: somebody sends the code with another app, or answers a call.</summary>
        public const int TicksUntilLostWhileIdle = 180 * CombatClock.TicksPerSecond;

        /// <summary>Below two ticks nobody feels a delay. With more than five, the own fighter answers too late.</summary>
        public const int LeastInputDelay = 2;

        public const int MostInputDelay = 5;

        /// <summary>For a match that begins before the connection was measured.</summary>
        private const int UsualInputDelay = 3;

        /// <summary>So long nobody has to be told that something is wrong.</summary>
        public const int TicksUntilWorry = CombatClock.TicksPerSecond / 2;

        /// <summary>A shorter one is only a slow picture.</summary>
        private const int TicksUntilSeen = 3;
        private const int TicksBetweenNews = 6;

        /// <summary>One of them will arrive.</summary>
        private const int Goodbyes = 3;
        private const int MostMatches = 1 << 20;

        private readonly ILine _line;
        private readonly ulong _rules;
        private readonly int _fighters;
        private readonly int _arenas;
        private readonly PingMeter _ping = new PingMeter();
        private readonly PacketBytes _incoming = new PacketBytes();
        private readonly PacketBytes _outgoing = new PacketBytes();
        private readonly PressPacket _heard = new PressPacket();
        private readonly PressPacket _said = new PressPacket();
        private int _otherMatch;
        private int _otherArena;
        private int _ticks;

        /// <summary>The newest news of the other one: when they said it, by their own count, and when it was heard.</summary>
        private int _heardStamp;
        private int _heardAt;

        /// <summary>For how many ticks the match has been standing still without a break.</summary>
        private int _stop;
        private FighterButtons _unused;

        /// <param name="isCreator">Whether this one opened the room. True on exactly one of the two devices.</param>
        /// <param name="rules">From <see cref="RulesPrint"/>.</param>
        /// <param name="fighters">How many there are to choose from.</param>
        /// <param name="arenas">How many there are to choose from.</param>
        public Room(ILine line, bool isCreator, ulong rules, int fighters, int arenas)
        {
            _line = line ?? throw new ArgumentNullException(nameof(line));
            IsCreator = isCreator;
            _rules = rules;
            _fighters = fighters;
            _arenas = arenas;
        }

        public bool IsCreator { get; }
        public RoomEnd End { get; private set; }
        public RoomStage Stage { get; private set; }

        /// <summary>The place in the list of fighters.</summary>
        public int Fighter { get; private set; }

        /// <summary>Whoever opened the room chooses it.</summary>
        public int Arena => IsCreator ? OwnArena : _otherArena;

        /// <summary>Whether the other one is here.</summary>
        public bool HasOther { get; private set; }

        /// <summary>What the player is called: a place in <see cref="PlayerNames"/>.</summary>
        public int Name { get; private set; }

        public int OtherName { get; private set; }
        public int OtherFighter { get; private set; }
        public RoomStage OtherStage { get; private set; }

        /// <summary>Counted from 1. 0 before the first one.</summary>
        public int MatchNumber { get; private set; }

        /// <summary>What was decided for the current match. A choice that is changed later counts for the next one.</summary>
        public int MatchFighter { get; private set; }

        public int MatchOtherFighter { get; private set; }
        public int MatchArena { get; private set; }

        /// <summary>Whether both walk in first. A rematch of the same two in the same place goes on at once.</summary>
        public bool MatchHasEntrance { get; private set; }

        /// <summary>How many ticks a press waits before it counts, on both devices. The worse the connection was before the match, the more:
        /// what waits need not be guessed, so less has to be put right.</summary>
        public int MatchInputDelay { get; private set; }

        /// <summary>How long something needs to the other device and back while nobody fights, in ticks. 0 until it is known.</summary>
        public int RoundTrip => _ping.Ticks;

        /// <summary>The current match, or the last one. Null before the first one.</summary>
        public RollbackSide Side { get; private set; }

        /// <summary>For how many ticks nothing was heard of the other one.</summary>
        public int SilentTicks { get; private set; }

        /// <summary>Until a match ends because nothing is heard any more. A second that has begun counts as a whole one.</summary>
        public int SecondsUntilLost =>
            Math.Max(0, TicksUntilLost - SilentTicks + CombatClock.TicksPerSecond - 1) / CombatClock.TicksPerSecond;

        /// <summary>In the current match, without what the internet adds to every packet.</summary>
        public long BytesSent { get; private set; }

        public long BytesReceived { get; private set; }
        public int PacketsSent { get; private set; }
        public int PacketsReceived { get; private set; }

        /// <summary>How often a wrong guess was put right in the current match.</summary>
        public int Jumps { get; private set; }

        /// <summary>All ticks that were played again for that.</summary>
        public int TicksPlayedAgain { get; private set; }

        public int DeepestJump { get; private set; }

        /// <summary>How often the match stood still for a tick, to wait for the other one or to let them catch up.</summary>
        public int TicksStoodStill { get; private set; }

        /// <summary>How often it stood still for so long that somebody sees it.</summary>
        public int Stops { get; private set; }

        /// <summary>In ticks.</summary>
        public int LongestStop { get; private set; }

        /// <summary>Whether the current match has its final result, or has to stop because the two devices disagree.</summary>
        public bool IsMatchDone => Side != null && (Side.IsOver || Side.Agreement.IsBroken);

        private int OwnArena { get; set; }

        public void Introduce(int name) => Name = InRange(name, PlayerNames.Count);

        /// <summary>Counts for the next match.</summary>
        public void ChooseFighter(int index) => Fighter = InRange(index, _fighters);

        public void ChooseArena(int index)
        {
            if (!IsCreator) throw new InvalidOperationException("Only the one who opened the room chooses the arena.");

            OwnArena = InRange(index, _arenas);
        }

        /// <summary>Ready to fight, or to fight again. When both are, the match is prepared.</summary>
        /// <returns>False when this is not the time for it.</returns>
        public bool SayReady() => Go(RoomStage.Choosing, RoomStage.Ready) || (IsMatchDone && Go(RoomStage.Playing, RoomStage.Ready));

        /// <summary>Not ready after all, or back from a match that is done.</summary>
        /// <returns>False when this is not the time for it.</returns>
        public bool SayChoosing() => Go(RoomStage.Ready, RoomStage.Choosing) || (IsMatchDone && Go(RoomStage.Playing, RoomStage.Choosing));

        /// <summary>Call it in <see cref="RoomStage.Preparing"/>, when everything for the match is loaded.</summary>
        /// <param name="own">The numbers of <see cref="MatchFighter"/>.</param>
        /// <param name="other">The numbers of <see cref="MatchOtherFighter"/>.</param>
        public void SayPrepared(FighterData own, FighterData other)
        {
            if (Stage != RoomStage.Preparing) throw new InvalidOperationException("There is no match to prepare.");

            Side = new RollbackSide(own, other, IsCreator, MatchInputDelay, MatchHasEntrance);
            _unused = FighterButtons.None;
            Stage = RoomStage.Prepared;
        }

        /// <summary>Tells the other one, so that they need not wait for nothing.</summary>
        public void Leave()
        {
            _outgoing.BeginWriting();
            _outgoing.Write((ulong)Kind.Goodbye);
            for (var i = 0; i < Goodbyes && _line.IsOpen; i++) Send();
        }

        /// <summary>One tick: hears the other one, plays the match if there is one, and says what is new.</summary>
        /// <param name="input">Presses that come while the match has to wait are kept for the next tick.</param>
        /// <returns>Whether a tick of the match was played, so picture and sound take one too.</returns>
        public bool Pass(in FighterInput input)
        {
            if (End != RoomEnd.None) return false;

            Listen();
            if (End != RoomEnd.None) return false;

            Decide();
            var hasPlayed = Stage == RoomStage.Playing && Play(input);
            Speak();
            _ticks++;
            return hasPlayed;
        }

        private bool Play(in FighterInput input)
        {
            _unused |= input.Pressed;
            if (!Side.Advance(new FighterInput(input.Held, _unused)))
            {
                if (!IsMatchDone) CountStop();
                return false;
            }

            _stop = 0;
            _unused = FighterButtons.None;
            var again = Side.TicksPlayedAgain;
            if (again == 0) return true;

            Jumps++;
            TicksPlayedAgain += again;
            DeepestJump = Math.Max(DeepestJump, again);
            return true;
        }

        private void CountStop()
        {
            TicksStoodStill++;
            _stop++;
            LongestStop = Math.Max(LongestStop, _stop);
            if (_stop == TicksUntilSeen) Stops++;
        }

        private void Listen()
        {
            SilentTicks++;
            for (var count = _line.Receive(_incoming.Bytes); count > 0; count = _line.Receive(_incoming.Bytes))
            {
                _incoming.BeginReading(count);
                BytesReceived += count;
                PacketsReceived++;
                Hear((Kind)_incoming.Read((int)Kind.Goodbye));
                if (End != RoomEnd.None) return;
            }

            // Whoever opened the room waits for a friend as long as they like.
            var most = Stage == RoomStage.Playing && !IsMatchDone ? TicksUntilLost : TicksUntilLostWhileIdle;
            if (!_line.IsOpen || (SilentTicks > most && (HasOther || !IsCreator))) End = RoomEnd.LineLost;
        }

        private void Hear(Kind kind)
        {
            switch (kind)
            {
                case Kind.News:
                    HearNews();
                    break;
                case Kind.Presses:
                    HearPresses();
                    break;
                case Kind.Goodbye when !_incoming.IsFaulty && _incoming.IsAtEnd:
                    End = RoomEnd.OtherLeft;
                    break;
            }
        }

        private void HearNews()
        {
            // These two come first in every version, or two versions could not find out that they differ.
            var protocol = _incoming.Read(int.MaxValue);
            var rules = _incoming.Read();
            if (_incoming.IsFaulty) return;

            if (protocol != Protocol || rules != _rules)
            {
                End = RoomEnd.DifferentVersion;
                return;
            }

            var match = _incoming.Read(MostMatches);
            var stage = (RoomStage)_incoming.Read((int)RoomStage.Playing);
            var fighter = _incoming.Read(_fighters - 1);
            var arena = _incoming.Read(_arenas - 1);
            var matchFighter = _incoming.Read(_fighters - 1);
            var matchOtherFighter = _incoming.Read(_fighters - 1);
            var matchArena = _incoming.Read(_arenas - 1);
            var matchInputDelay = _incoming.Read(RollbackSide.MostInputDelay);
            var stamp = _incoming.Read(int.MaxValue);
            var answered = _incoming.Read(int.MaxValue);
            var kept = _incoming.Read(int.MaxValue);
            var name = _incoming.Read(PlayerNames.Count - 1);
            if (_incoming.IsFaulty || !_incoming.IsAtEnd) return;

            SilentTicks = 0;
            HasOther = true;
            Measure(stamp, answered, kept);
            (_otherMatch, OtherStage, OtherFighter, _otherArena, OtherName) = (match, stage, fighter, arena, name);
            if (IsCreator || match != MatchNumber + 1 || stage < RoomStage.Preparing) return;

            // It was this one's own choice when they decided, even if it was changed a moment ago.
            Prepare(matchOtherFighter, matchFighter, matchArena, matchInputDelay);
        }

        /// <param name="stamp">When they said it, by their own count.</param>
        /// <param name="answered">The newest stamp of this side that they had heard, or 0.</param>
        /// <param name="kept">How many ticks ago they had heard it.</param>
        private void Measure(int stamp, int answered, int kept)
        {
            // Packets can overtake each other.
            if (stamp <= _heardStamp) return;

            (_heardStamp, _heardAt) = (stamp, _ticks);
            if (answered > 0) _ping.Add(_ticks + 1L - answered - kept);
        }

        private void HearPresses()
        {
            var match = _incoming.Read(MostMatches);
            if (_incoming.IsFaulty || match != MatchNumber || Side == null || !_heard.ReadFrom(_incoming)) return;

            SilentTicks = 0;
            (_otherMatch, OtherStage) = (match, RoomStage.Playing);
            Side.Receive(_heard);
        }

        private void Decide()
        {
            if (!HasOther || _otherMatch != MatchNumber) return;

            if (IsCreator && Stage == RoomStage.Ready && OtherStage == RoomStage.Ready) Prepare(Fighter, OtherFighter, OwnArena, InputDelayFor(_ping.SlowTicks));
            else if (Stage == RoomStage.Prepared && OtherStage >= RoomStage.Prepared) Stage = RoomStage.Playing;
        }

        /// <summary>So much that most presses arrive before they count and nothing has to be guessed, as long as that is not too much to
        /// feel. Half of the way there and back, rounded up.</summary>
        /// <param name="slowRoundTrip">See <see cref="PingMeter.SlowTicks"/>.</param>
        private static int InputDelayFor(int slowRoundTrip) =>
            slowRoundTrip == 0 ? UsualInputDelay : Math.Clamp((slowRoundTrip + 1) / 2, LeastInputDelay, MostInputDelay);

        private void Prepare(int fighter, int otherFighter, int arena, int inputDelay)
        {
            // Both devices know what the last match was, so they decide the same.
            MatchHasEntrance = MatchNumber == 0 || (fighter, otherFighter, arena) != (MatchFighter, MatchOtherFighter, MatchArena);
            MatchNumber++;
            MatchInputDelay = inputDelay;
            (MatchFighter, MatchOtherFighter, MatchArena) = (fighter, otherFighter, arena);
            (BytesSent, BytesReceived, PacketsSent, PacketsReceived) = (0, 0, 0, 0);
            (Jumps, TicksPlayedAgain, DeepestJump, TicksStoodStill) = (0, 0, 0, 0);
            (Stops, LongestStop, _stop) = (0, 0, 0);
            Side = null;
            Stage = RoomStage.Preparing;
        }

        private void Speak()
        {
            var plays = Stage == RoomStage.Playing;

            // The other one may still need the last presses to see the end, also when this one has already gone on.
            var isMissed = Side != null && _otherMatch == MatchNumber && OtherStage == RoomStage.Playing;
            if (plays || isMissed) SayPresses();
            if (!plays && _ticks % TicksBetweenNews == 0) SayNews();
        }

        private void SayNews()
        {
            _outgoing.BeginWriting();
            _outgoing.Write((ulong)Kind.News);
            _outgoing.Write(Protocol);
            _outgoing.Write(_rules);
            _outgoing.Write((ulong)MatchNumber);
            _outgoing.Write((ulong)Stage);
            _outgoing.Write((ulong)Fighter);
            _outgoing.Write((ulong)OwnArena);
            _outgoing.Write((ulong)MatchFighter);
            _outgoing.Write((ulong)MatchOtherFighter);
            _outgoing.Write((ulong)MatchArena);
            _outgoing.Write((ulong)MatchInputDelay);

            // Counted from 1, because 0 means that nothing was heard yet.
            _outgoing.Write((ulong)_ticks + 1);
            _outgoing.Write((ulong)_heardStamp);
            _outgoing.Write((ulong)(_ticks - _heardAt));
            _outgoing.Write((ulong)Name);
            Send();
        }

        private void SayPresses()
        {
            _outgoing.BeginWriting();
            _outgoing.Write((ulong)Kind.Presses);
            _outgoing.Write((ulong)MatchNumber);
            Side.Write(_said);
            _said.WriteTo(_outgoing);
            Send();
        }

        private void Send()
        {
            if (_outgoing.IsFaulty) throw new InvalidOperationException("A packet became too long to send.");

            _line.Send(_outgoing.Bytes, _outgoing.Count);
            BytesSent += _outgoing.Count;
            PacketsSent++;
        }

        private bool Go(RoomStage from, RoomStage to)
        {
            if (Stage != from) return false;

            Stage = to;
            return true;
        }

        private static int InRange(int index, int count) =>
            index >= 0 && index < count ? index : throw new ArgumentOutOfRangeException(nameof(index), index, $"There are {count}.");

        private enum Kind
        {
            Nothing,
            News,
            Presses,
            Goodbye,
        }
    }
}
