using System;
using System.Linq;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Online;

namespace Threnos.Tests
{
    /// <summary>Two devices in one room, over a made-up bad connection that carries bytes.</summary>
    public sealed class RoomTests
    {
        private const ulong Rules = 12345;
        private const int Arenas = 3;
        private const int LongestMatch = 40000;

        /// <summary>Longer than anything needs that is said again and again, even when some of it is lost.</summary>
        private const int AWhile = 120;

        /// <summary>Of a connection that is broken for 200 ms, in ticks.</summary>
        private const int ShortGap = 12;

        /// <summary>150 ms there and back, uneven, and 5 of 100 packets are lost.</summary>
        private static readonly LineQuality BadLine = new LineQuality(4, 3, 5);

        private FighterData[] _data;
        private ByteLine _creatorLine;
        private ByteLine _guestLine;
        private Room _creator;
        private Room _guest;
        private int _now;

        [SetUp]
        public void OpenTheRoom()
        {
            _data = SixFighters.Load();
            Open(BadLine, Rules);
        }

        [Test]
        public void EachSeesWhatTheOtherChooses()
        {
            _creator.ChooseFighter(4);
            _creator.ChooseArena(2);
            _guest.ChooseFighter(5);
            _creator.Introduce(PlayerNames.Count - 1);
            _guest.Introduce(1234);
            Pass(AWhile);

            Assert.That(_creator.HasOther && _guest.HasOther, Is.True);
            Assert.That((_guest.OtherName, _creator.OtherName), Is.EqualTo((PlayerNames.Count - 1, 1234)));
            Assert.That((_guest.OtherFighter, _guest.Arena), Is.EqualTo((4, 2)));
            Assert.That(_creator.OtherFighter, Is.EqualTo(5));
            Assert.Throws<InvalidOperationException>(() => _guest.ChooseArena(1));
        }

        [Test]
        public void TheMatchBegins_OnlyWhenBothAreReady_AndBothHaveLoaded()
        {
            _creator.ChooseFighter(1);
            _creator.ChooseArena(1);
            _guest.ChooseFighter(3);
            Assert.That(_creator.SayReady(), Is.True);
            Pass(AWhile);
            Assert.That(_creator.Stage, Is.EqualTo(RoomStage.Ready));
            Assert.That(_guest.OtherStage, Is.EqualTo(RoomStage.Ready));

            Assert.That(_creator.SayChoosing(), Is.True, "They changed their mind.");
            _guest.SayReady();
            Pass(AWhile);
            Assert.That(_guest.Stage, Is.EqualTo(RoomStage.Ready));

            _creator.SayReady();
            Pass(AWhile);
            foreach (var room in new[] { _creator, _guest })
            {
                Assert.That(room.Stage, Is.EqualTo(RoomStage.Preparing));
                Assert.That((room.MatchNumber, room.MatchArena), Is.EqualTo((1, 1)));
            }

            Assert.That((_creator.MatchFighter, _creator.MatchOtherFighter), Is.EqualTo((1, 3)));
            Assert.That((_guest.MatchFighter, _guest.MatchOtherFighter), Is.EqualTo((3, 1)));

            Prepare(_creator);
            Pass(AWhile);
            Assert.That(_creator.Stage, Is.EqualTo(RoomStage.Prepared), "The other one still loads.");
            Prepare(_guest);
            Pass(AWhile);
            Assert.That((_creator.Stage, _guest.Stage), Is.EqualTo((RoomStage.Playing, RoomStage.Playing)));
            Assert.That(_guest.Side.Match.Phase, Is.EqualTo(MatchPhase.Entrance));
            Assert.That(_guest.Side.Match.Fight.Fighter.Data, Is.SameAs(_data[3]));
            Assert.That(_creator.Side.Match.Fight.Fighter.Data, Is.SameAs(_data[1]));
        }

        /// <summary>As the plan asks of two phones: ten matches in a row, and never a difference.</summary>
        [Test]
        public void TenMatchesInARow_EndTheSameForBoth()
        {
            var (bytes, packets) = (0L, 0L);
            var seconds = 0.0;
            for (var number = 1; number <= 10; number++)
            {
                _creator.ChooseFighter(number % _data.Length);
                _guest.ChooseFighter(number * 5 % _data.Length);
                PlayAMatch(number);
                var (one, other) = (_creator.Side, _guest.Side);
                Assert.That(_creator.MatchNumber, Is.EqualTo(number));
                Assert.That(one.Agreement.IsBroken || other.Agreement.IsBroken, Is.False);
                Assert.That(one.Match.FighterRounds, Is.EqualTo(other.Match.OpponentRounds));
                Assert.That(one.Match.OpponentRounds, Is.EqualTo(other.Match.FighterRounds));
                Assert.That(one.Match.Outcome, Is.Not.EqualTo(MatchOutcome.Undecided));
                Assert.That(one.Agreement.LastEqualTick, Is.GreaterThan(one.Tick - 4 * Agreement.TicksBetweenChecks));
                Assert.That(one.RoundTrip, Is.InRange(8, 16), "4 to 7 ticks each way, and up to one on each side until it is read.");
                bytes += _creator.BytesSent;
                packets += _creator.PacketsSent;
                seconds += one.Tick / (double)CombatClock.TicksPerSecond;
            }

            TestContext.WriteLine(
                $"{seconds:F0} seconds. One side sends {bytes / seconds:F0} bytes and {packets / seconds:F0} packets a second, " +
                $"{bytes / (double)packets:F0} bytes each. The longest had {_creatorLine.LongestPacket}.");
        }

        [Test]
        public void BothWalkIn_BeforeANewMatch_AndARematchGoesOnAtOnce()
        {
            PlayAMatch(1);
            Expect(true, "The first one.");
            PlayAMatch(2);
            Expect(false, "The same two in the same place.");
            _guest.ChooseFighter(2);
            PlayAMatch(3);
            Expect(true, "Somebody new.");
            _creator.ChooseArena(1);
            PlayAMatch(4);
            Expect(true, "Another place.");

            void Expect(bool isExpected, string why)
            {
                Assert.That((_creator.MatchHasEntrance, _guest.MatchHasEntrance), Is.EqualTo((isExpected, isExpected)), why);
                Assert.That(_creator.Side.Agreement.IsBroken || _guest.Side.Agreement.IsBroken, Is.False, why);
            }
        }

        /// <summary>The other one still needs the last presses to see how it ended.</summary>
        [Test]
        public void WhoeverGoesOnAtOnce_DoesNotStopTheOtherBeforeTheEnd()
        {
            var wasFirst = 0;
            for (var number = 1; number <= 8; number++)
            {
                Open(BadLine, Rules);
                Start();
                var hands = Hands(number);
                for (var i = 0; i < LongestMatch && !_creator.Side.IsOver && !_guest.Side.IsOver; i++) Pass(1, hands);
                var (first, other) = _creator.Side.IsOver ? (_creator, _guest) : (_guest, _creator);
                if (!other.Side.IsOver) wasFirst++;
                Assert.That(first.SayReady(), Is.True);
                Pass(AWhile);

                Assert.That(other.Side.IsOver, Is.True);
                Assert.That(other.Stage, Is.EqualTo(RoomStage.Playing));
            }

            Assert.That(wasFirst, Is.GreaterThan(3), "They were nearly always done at the same moment, so this shows nothing.");
        }

        [Test]
        public void AfterTheMatch_TheWinnerStillMoves_WhenTheOtherHasGoneOn()
        {
            Start();
            var hands = Hands(3);
            for (var i = 0; i < LongestMatch && !(_creator.Side.IsOver && _guest.Side.IsOver); i++) Pass(1, hands);
            _creator.SayChoosing();
            var before = _guest.Side.Tick;
            Pass(300);

            Assert.That(_guest.Side.Tick, Is.EqualTo(before + 300));
        }

        [Test]
        public void AnotherVersion_IsNotPlayedAgainst()
        {
            Open(BadLine, Rules + 1);
            Pass(AWhile);

            Assert.That((_creator.End, _guest.End), Is.EqualTo((RoomEnd.DifferentVersion, RoomEnd.DifferentVersion)));
        }

        [Test]
        public void WhoeverLeaves_SaysSo()
        {
            Start();
            Pass(AWhile);
            _guest.Leave();
            Pass(AWhile);

            Assert.That(_creator.End, Is.EqualTo(RoomEnd.OtherLeft));
        }

        [Test]
        public void ASilentLine_IsGivenUpAfterHalfAMinute_AndAShorterGapIsNot()
        {
            Start();
            Pass(AWhile);
            var tick = _creator.Side.Tick;
            _creatorLine.IsSilent = _guestLine.IsSilent = true;
            Pass(Room.TicksUntilLost - 60);
            Assert.That(_creator.End, Is.EqualTo(RoomEnd.None));
            Assert.That(_creator.Side.Tick, Is.LessThan(tick + 30), "The match waits.");
            Assert.That(_creator.SilentTicks, Is.GreaterThan(Room.TicksUntilWorry));
            Assert.That(_creator.SecondsUntilLost, Is.InRange(1, 2), "What the player is told.");

            _creatorLine.IsSilent = _guestLine.IsSilent = false;
            Pass(300);
            Assert.That(_creator.Side.Tick, Is.GreaterThan(tick + 250), "It goes on.");
            Assert.That(_creator.Side.Agreement.IsBroken, Is.False);

            _creatorLine.IsSilent = _guestLine.IsSilent = true;
            Pass(Room.TicksUntilLost + 60);
            Assert.That((_creator.End, _guest.End), Is.EqualTo((RoomEnd.LineLost, RoomEnd.LineLost)));
        }

        /// <summary>Mobile data often holds everything back for a fifth of a second.</summary>
        [Test]
        public void AShortGapInTheConnection_DoesNotStopTheFight()
        {
            Open(new LineQuality(2, 0, 0), Rules);
            Start();
            Pass(AWhile);
            var before = (_creator.TicksStoodStill, _guest.TicksStoodStill);
            _creatorLine.IsSilent = _guestLine.IsSilent = true;
            Pass(ShortGap);
            _creatorLine.IsSilent = _guestLine.IsSilent = false;
            Pass(AWhile);

            Assert.That((_creator.TicksStoodStill, _guest.TicksStoodStill), Is.EqualTo(before));
            Assert.That(_creator.Side.Agreement.IsBroken, Is.False);
        }

        /// <summary>For the report: many short stops feel different from a long one.</summary>
        [Test]
        public void TheRoomKnows_HowOftenAndHowLongTheFightStood()
        {
            Open(new LineQuality(2, 0, 0), Rules);
            Start();
            Pass(AWhile);
            Assert.That((_creator.Stops, _creator.LongestStop), Is.EqualTo((0, 0)));
            foreach (var gap in new[] { 60, 40 })
            {
                _creatorLine.IsSilent = _guestLine.IsSilent = true;
                Pass(gap);
                _creatorLine.IsSilent = _guestLine.IsSilent = false;
                Pass(AWhile);
            }

            Assert.That(_creator.Stops, Is.EqualTo(2));
            Assert.That(_creator.LongestStop, Is.InRange(60 - RollbackSide.MostGuessedTicks - 5, 60));
            Assert.That(_creator.TicksStoodStill, Is.GreaterThan(_creator.LongestStop));
        }

        /// <summary>Somebody who sends the code with another app is not there for a while.</summary>
        [Test]
        public void WhileNobodyFights_AFriendMayBeAwayForThreeMinutes()
        {
            Pass(AWhile);
            _creatorLine.IsSilent = _guestLine.IsSilent = true;
            Pass(Room.TicksUntilLostWhileIdle - 60);
            Assert.That((_creator.End, _guest.End), Is.EqualTo((RoomEnd.None, RoomEnd.None)));

            _creatorLine.IsSilent = _guestLine.IsSilent = false;
            Start();
            _creator.Leave();
            Pass(AWhile);
            Assert.That(_guest.End, Is.EqualTo(RoomEnd.OtherLeft));

            Open(BadLine, Rules);
            Pass(AWhile);
            _creatorLine.IsSilent = _guestLine.IsSilent = true;
            Pass(Room.TicksUntilLostWhileIdle + 60);
            Assert.That((_creator.End, _guest.End), Is.EqualTo((RoomEnd.LineLost, RoomEnd.LineLost)));
        }

        /// <summary>One way in ticks, how much longer some packets take, and the ticks that a press then waits.</summary>
        [TestCase(0, 0, 2)]
        [TestCase(2, 0, 2)]
        [TestCase(2, 4, 5)]
        [TestCase(4, 1, 5)]
        [TestCase(6, 1, 5)]
        [TestCase(12, 3, 5)]
        public void TheSlowerTheConnection_TheLongerAPressWaits_OnBothDevicesAlike(int delay, int unevenness, int expected)
        {
            Open(new LineQuality(delay, unevenness, 5), Rules);
            Pass(2 * AWhile);
            Assert.That(_creator.RoundTrip, Is.InRange(2 * delay, 2 * (delay + unevenness) + 2));
            Assert.That(_guest.RoundTrip, Is.InRange(2 * delay, 2 * (delay + unevenness) + 2));

            Start();
            Assert.That((_creator.MatchInputDelay, _guest.MatchInputDelay), Is.EqualTo((expected, expected)));
        }

        [Test]
        public void ADeviceThatWasAway_IsNotTakenForASlowConnection()
        {
            Pass(2 * AWhile);
            var before = _creator.RoundTrip;

            // Its clock stands still, and everything that was sent to it waits.
            for (var i = 0; i < 600; i++) Pass(1, guestIsAway: true);
            Pass(60);

            Assert.That(_creator.RoundTrip, Is.InRange(before - 2, before + 2));
            Assert.That(_guest.RoundTrip, Is.InRange(before - 2, before + 2));
        }

        [Test]
        public void ACutLine_IsKnownAtOnce()
        {
            Start();
            _creatorLine.IsOpen = false;
            Pass(1);

            Assert.That(_creator.End, Is.EqualTo(RoomEnd.LineLost));
        }

        [Test]
        public void WhoeverOpenedTheRoom_WaitsForAFriendAsLongAsTheyLike()
        {
            for (var i = 0; i < 10 * Room.TicksUntilLost; i++) _creator.Pass(default);

            Assert.That(_creator.End, Is.EqualTo(RoomEnd.None));
            Assert.That(_creator.HasOther, Is.False);
        }

        /// <summary>A stranger can send anything. It must not stop the game, and not change the match.</summary>
        [Test]
        public void Nonsense_IsThrownAway()
        {
            Start();
            var hands = Hands(5);
            Pass(AWhile, hands);
            var random = new SeededRandom(9);
            for (var i = 0; i < 6000; i++)
            {
                var bytes = new byte[1 + random.Next(80)];
                for (var j = 0; j < bytes.Length; j++) bytes[j] = (byte)random.Next(256);

                // The right beginning gets further in. A true goodbye is one byte alone, and other rules would end the room.
                bytes[0] = (byte)(i % 4 == 0 ? 0 : 2);
                if (i % 2 == 0 && bytes.Length > 1) bytes[1] = 1;
                _guestLine.Throw(bytes, _now);
                Pass(1, hands);
            }

            Assert.That(_creator.End, Is.EqualTo(RoomEnd.None));
            Assert.That(_creator.Side.Tick, Is.GreaterThan(3000));
        }

        /// <summary>When the two devices disagree, the whole match has to fit into a packet, to find out why.</summary>
        [Test]
        public void ADisagreement_IsWrittenDownOnBothSides_AndTheRoomGoesOn()
        {
            Start();
            var hands = Hands(2);
            Pass(500, hands);
            for (var i = 0; i <= RollbackSide.MostGuessedTicks; i++)
            {
                // Again and again, because going back takes the last ticks away.
                _guest.Side.Match.Fight.HurtFighter(1);
                Pass(1, hands);
            }

            Pass(200, hands);

            foreach (var room in new[] { _creator, _guest })
            {
                Assert.That(room.Side.Agreement.IsBroken, Is.True);
                Assert.That(room.Side.Agreement.Differences, Has.Some.StartsWith("Second.Health: "));
                Assert.That(room.SayChoosing(), Is.True);
            }

            Assert.That(_guestLine.LongestPacket, Is.LessThan(PacketBytes.MostBytes));
            TestContext.WriteLine($"The longest packet had {_guestLine.LongestPacket} bytes.");
            PlayAMatch(2);
            Assert.That(_guest.Side.Agreement.IsBroken, Is.False);
        }

        [Test]
        public void ThePrintOfTheRules_ChangesWithEveryLetter()
        {
            var print = RulesPrint.Of(new[] { "1.0", "ab", "c" });

            Assert.That(RulesPrint.Of(new[] { "1.0", "ab", "c" }), Is.EqualTo(print));
            Assert.That(RulesPrint.Of(new[] { "1.0", "a", "bc" }), Is.Not.EqualTo(print));
            Assert.That(RulesPrint.Of(new[] { "1.1", "ab", "c" }), Is.Not.EqualTo(print));
        }

        private void Open(LineQuality quality, ulong guestRules)
        {
            _now = 0;
            (_creatorLine, _guestLine) = ByteLine.Pair(quality, 1);
            _creator = new Room(_creatorLine, isCreator: true, Rules, _data.Length, Arenas);
            _guest = new Room(_guestLine, isCreator: false, guestRules, _data.Length, Arenas);
        }

        private void Start()
        {
            _creator.SayReady();
            _guest.SayReady();
            Pass(AWhile);
            Prepare(_creator);
            Prepare(_guest);
            Pass(AWhile);
            Assert.That((_creator.Stage, _guest.Stage), Is.EqualTo((RoomStage.Playing, RoomStage.Playing)));
        }

        private void PlayAMatch(int seed)
        {
            Start();
            var hands = Hands(seed);
            for (var i = 0; i < LongestMatch && !(_creator.Side.IsOver && _guest.Side.IsOver); i++) Pass(1, hands);
            Assert.That(_creator.Side.IsOver && _guest.Side.IsOver, Is.True, "It never ended.");
            Pass(AWhile);
        }

        private void Prepare(Room room) => room.SayPrepared(_data[room.MatchFighter], _data[room.MatchOtherFighter]);

        private IHands[] Hands(int seed) => new IHands[]
        {
            new EchoHands(SixFighters.LoadMind(_data[_creator.MatchFighter].Id), seed, playsFighter: true),
            new EchoHands(SixFighters.LoadMind(_data[_guest.MatchFighter].Id), seed + 50, playsFighter: true),
        };

        private void Pass(int ticks, IHands[] hands = null, bool guestIsAway = false)
        {
            for (var i = 0; i < ticks; i++, _now++)
            {
                _creatorLine.Now = _guestLine.Now = _now;
                _creator.Pass(hands == null || _creator.Side == null ? default : hands[0].Press(_creator.Side.Match));
                if (!guestIsAway) _guest.Pass(hands == null || _guest.Side == null ? default : hands[1].Press(_guest.Side.Match));
            }
        }
    }
}
