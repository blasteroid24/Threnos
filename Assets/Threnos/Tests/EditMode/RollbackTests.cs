using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Online;

namespace Threnos.Tests
{
    /// <summary>Two sides on one computer, each with its own match, over a made-up bad connection. Nothing here knows the time.</summary>
    public sealed class RollbackTests
    {
        /// <summary>As in <c>THRENOS_MATCHES=1000 tools/test.sh</c>: so many for each connection and input delay.</summary>
        private const string MatchesVariable = "THRENOS_MATCHES";

        /// <summary>The slowest start of one side against the other in these tests, in ticks.</summary>
        private const int MostHeadStart = 6;

        /// <summary>150 ms there and back. One way it takes 67 to 83 ms, and 5 of 100 packets are lost.</summary>
        private static readonly LineQuality BadLine = new LineQuality(4, 1, 5);

        /// <summary>150 ms in each direction, between 133 and 167. Much worse than a game should be played on.</summary>
        private static readonly LineQuality TerribleLine = new LineQuality(8, 2, 5);

        private static readonly LineQuality CutLine = new LineQuality(0, 0, 100);

        private FighterData[] _fighters;
        private Dictionary<string, MindData> _minds;

        [OneTimeSetUp]
        public void Load()
        {
            _fighters = SixFighters.Load();
            _minds = SixFighters.LoadMinds();
        }

        /// <summary>All 36 pairs, one half of the matches played by the computer opponent on both sides and the other half at random.</summary>
        [TestCase(false, 0)]
        [TestCase(false, 2)]
        [TestCase(false, 3)]
        [TestCase(true, 0)]
        [TestCase(true, 2)]
        [TestCase(true, 3)]
        public void OverABadLine_BothSidesEndEqual_AndShowEveryEventOnce(bool isTerrible, int inputDelay)
        {
            var pairs = _fighters.Length * _fighters.Length;
            var matches = int.TryParse(Environment.GetEnvironmentVariable(MatchesVariable), out var wanted) ? wanted : pairs;
            var results = new ConcurrentBag<Result>();
            Parallel.For(0, matches, number => results.Add(Play(number, isTerrible ? TerribleLine : BadLine, inputDelay)));

            TestContext.WriteLine(Describe(results.ToArray()));
            Assert.That(results.Select(result => result.Fault).Where(fault => fault != null), Is.Empty);
            Assert.That(results.Sum(result => result.Lost), Is.GreaterThan(matches * 100), "The line was not bad.");
            Assert.That(results.Sum(result => result.Jumps.Skip(1).Sum()), Is.GreaterThan(matches * 10), "Nothing had to be corrected.");
        }

        /// <summary>As if something in the code were not the same on both devices.</summary>
        [Test]
        public void SidesThatDiffer_BothStop_AndSayWhenAndWhat()
        {
            var match = Between(0, BadLine, 2);
            for (var i = 0; i < 400; i++) match.Step();
            var changedAt = match.Second.Side.Tick;
            match.Second.Side.Match.Fight.HurtFighter(7);
            for (var i = 0; i < 200; i++) match.Step();

            var (first, second) = (match.First.Side, match.Second.Side);
            var check = (changedAt / Agreement.TicksBetweenChecks + 1) * Agreement.TicksBetweenChecks;
            Assert.That(first.Agreement.BrokenAtTick, Is.EqualTo(check));
            Assert.That(second.Agreement.BrokenAtTick, Is.EqualTo(check));
            Assert.That(first.Agreement.LastEqualTick, Is.EqualTo(check - Agreement.TicksBetweenChecks));
            Assert.That(first.Agreement.Differences, Has.Some.StartsWith("Second.Health: "));
            Assert.That(second.Agreement.Differences.Count, Is.EqualTo(first.Agreement.Differences.Count));

            var stoppedAt = first.Tick;
            for (var i = 0; i < 20; i++) match.Step();
            Assert.That(first.Tick, Is.EqualTo(stoppedAt), "It went on.");
        }

        [Test]
        public void WithoutAWordFromTheOther_ASideWaitsAfterAQuarterOfASecond()
        {
            var match = Between(0, CutLine, 0);
            for (var i = 0; i < 30; i++) match.Step();

            Assert.That(RollbackSide.MostGuessedTicks, Is.EqualTo(CombatClock.TicksPerSecond / 4));
            Assert.That(match.First.Side.Tick, Is.EqualTo(RollbackSide.MostGuessedTicks));
            Assert.That(match.First.Side.MustWait, Is.True);
            Assert.That(match.First.Waited, Is.EqualTo(30 - RollbackSide.MostGuessedTicks));
            Assert.That(match.First.Side.Match.Fight.HasNewFrames, Is.False, "It would be heard again on every tick of the wait.");
        }

        /// <summary>The other one dashes, but that is known only some ticks later, when frame 1 is over.</summary>
        [Test]
        public void ADashKnownLate_StillReachesItsFirstFrame_AndOnlyOnce()
        {
            var fighter = _fighters[0];
            var match = new OnlineMatch(
                fighter, fighter, new Script(default), new Script(FighterButtons.Forward), new LineQuality(4, 0, 0), inputDelay: 0, seed: 1);
            var (starts, frame) = (0, 0);
            match.First.Shows = side =>
            {
                var other = side.Match.Fight.Opponent;
                if (other.Action != FighterAction.DashForward || !other.JustReached(1)) return;

                starts++;
                frame = other.Frame;
            };
            for (var i = 0; i < Match.IntroTicks + 60; i++) match.Step();

            Assert.That(starts, Is.EqualTo(1));
            Assert.That(frame, Is.GreaterThan(1), "It was known at once, so this shows nothing.");
        }

        /// <summary>The picture leads a fighter softly to the right place. For that it has to know exactly how far it was off.</summary>
        [Test]
        public void AfterAWrongGuess_TheHopLeadsFromWhereTheyWereShown_ToWhereTheyAre()
        {
            var fighter = _fighters[0];
            var match = new OnlineMatch(
                fighter, fighter, new Script(default), new Script(FighterButtons.Forward), new LineQuality(6, 0, 0), inputDelay: 0, seed: 1);
            var side = match.First.Side;
            var shown = side.Match.Fight.Opponent.Position;
            var (tick, right, far, hops) = (0, default(GroundPosition), 0, 0);
            match.First.Shows = _ =>
            {
                var hop = side.OpponentHop;
                if (side.TicksPlayedAgain == 0) Assert.That(hop, Is.EqualTo(default(GroundPosition)), "Nothing was wrong.");
                else (tick, right, hops) = (side.Tick - 1, new GroundPosition(shown.X - hop.X, shown.Z - hop.Z), hops + 1);
                far = Math.Max(far, default(GroundPosition).DistanceTo(hop));
                shown = side.Match.Fight.Opponent.Position;
            };
            for (var i = 0; i < Match.IntroTicks + 60; i++) match.Step();

            // After the second flick they press nothing any more, so from then on every guess is right.
            var straight = new Match(fighter, fighter, isSecond: false);
            for (var i = 0; i < tick; i++) straight.Tick(PressAt(match.First, i), PressAt(match.Second, i));
            Assert.That(hops, Is.GreaterThan(1));
            Assert.That(far, Is.GreaterThan(100), "Nobody stood in a wrong place, so this shows nothing.");
            Assert.That(right, Is.EqualTo(straight.Fight.Opponent.Position));
        }

        /// <summary>Against the computer nothing changes: a frame is reached on the tick on which the fight comes to it.</summary>
        [Test]
        public void Offline_AFrameIsReachedOnItsTick()
        {
            var match = new Match(_fighters[3], _fighters[5], new OpponentMind(_minds[_fighters[5].Id], 1));
            var presses = new RandomPresses(_fighters[3], 2);
            for (var tick = 0; tick < 6000; tick++)
            {
                match.Tick(presses.Next());
                Assert.That(match.Fight.HasNewFrames, Is.EqualTo(match.Fight.HasAdvanced));
                Assert.That(match.JustReached(match.PhaseTick) && !match.JustReached(match.PhaseTick - 1), Is.True);
                foreach (var side in new[] { match.Fight.Fighter, match.Fight.Opponent })
                {
                    Assert.That(side.JustReached(side.Frame), Is.EqualTo(match.Fight.HasAdvanced));
                    Assert.That(side.JustReached(side.Frame - 1) || side.JustReached(side.Frame + 1), Is.False);
                }
            }
        }

        [Test]
        public void AnInputDelayOutOfRange_IsRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new RollbackSide(_fighters[0], _fighters[1], true, -1));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new RollbackSide(_fighters[0], _fighters[1], true, RollbackSide.MostInputDelay + 1));
        }

        private Result Play(int number, LineQuality line, int inputDelay)
        {
            var match = Between(number, line, inputDelay);
            var shown = new[] { new ShownLog(), new ShownLog() };
            match.First.Shows = side => shown[0].Look(side.Match, side.Tick - 1);
            match.Second.Shows = side => shown[1].Look(side.Match, side.Tick - 1);
            var result = new Result();
            var hasEnded = match.PlayToTheEnd();
            result.Take(match);
            result.Fault = match.IsBroken ? "The sides differ: " + string.Join("; ", match.First.Side.Agreement.Differences ?? Array.Empty<string>())
                : !hasEnded ? "It never ended."
                : CompareToStraight(match.First, match.Second, shown[0], result) ?? CompareToStraight(match.Second, match.First, shown[1], result);
            if (result.Fault != null) result.Fault = $"Match {number}: {result.Fault}";
            return result;
        }

        /// <summary>The same presses, played by one match that never goes back.</summary>
        private string CompareToStraight(OnlineMatch.Player player, OnlineMatch.Player other, ShownLog shown, Result result)
        {
            var (fighter, opponent) = (player.Side.Match.Fight.Fighter.Data, player.Side.Match.Fight.Opponent.Data);
            var straight = new Match(fighter, opponent, isSecond: !player.IsFirst);
            var happened = new ShownLog();
            for (var tick = 0; tick < player.Side.Tick; tick++)
            {
                straight.Tick(PressAt(player, tick), PressAt(other, tick));
                happened.Look(straight, tick);
            }

            var (straightEnd, onlineEnd) = (new SavedMoment(), new SavedMoment());
            straight.Save(straightEnd);
            player.Side.Match.Save(onlineEnd);
            if (straightEnd.ComputeChecksum() != onlineEnd.ComputeChecksum()) return "It ended differently from a match without a line.";
            if (player.Side.Agreement.LastEqualTick < player.Side.Tick - 2 * Agreement.TicksBetweenChecks) return "They stopped comparing.";

            var missing = ShownLog.CompareEvents(shown, happened, out var extra);
            if (missing > 0) return $"{missing} of {happened.EventCount} events were never shown.";
            if (extra != player.Side.FalseEvents) return $"{extra} events too many, but only {player.Side.FalseEvents} of them were wrong guesses.";

            result.Events += happened.EventCount;
            result.FalseEvents += extra;
            result.Frames += happened.FrameCount;
            result.MissingFrames += ShownLog.CompareFrames(shown, happened, out var extraFrames);
            result.ExtraFrames += extraFrames;
            return null;
        }

        /// <summary>One side can be a few ticks ahead, but only after the end, when presses do nothing.</summary>
        private static FighterInput PressAt(OnlineMatch.Player player, int tick) =>
            tick < player.Pressed.Count ? player.Pressed[tick] : default;

        private OnlineMatch Between(int number, LineQuality line, int inputDelay)
        {
            var fighter = _fighters[number % _fighters.Length];
            var opponent = _fighters[number / _fighters.Length % _fighters.Length];
            var isEcho = (number + number / _fighters.Length) % 2 == 0;
            return new OnlineMatch(
                fighter, opponent,
                isEcho ? new EchoHands(_minds[fighter.Id], 2 * number + 1, playsFighter: true) : new RandomHands(fighter, 2 * number + 1),
                isEcho ? new EchoHands(_minds[opponent.Id], 2 * number + 2, playsFighter: true) : new RandomHands(opponent, 2 * number + 2),
                line, inputDelay, number, headStart: number % (MostHeadStart + 1));
        }

        private static string Describe(Result[] results)
        {
            var ticks = results.Sum(result => (long)result.Ticks);
            var jumps = Enumerable.Range(0, RollbackSide.MostGuessedTicks + 1).Select(i => results.Sum(result => result.Jumps[i])).ToArray();
            var count = jumps.Skip(1).Sum();
            var length = jumps.Select((times, i) => times * i).Sum();
            var perSecond = CombatClock.TicksPerSecond / (double)ticks;
            return $"{results.Length} matches. Jumps a second: {count * perSecond:F1}, {length / (double)count:F1} ticks on average, " +
                $"by length from 1: {string.Join(" ", jumps.Skip(1).Select(times => $"{100.0 * times / count:F0}%"))}. " +
                $"Waited {100.0 * results.Sum(result => result.Waited) / (ticks + results.Sum(result => result.Waited)):F2}% of the time. " +
                $"{results.Sum(result => result.Events)} events shown once, and {results.Sum(result => result.FalseEvents)} that did not happen. " +
                $"Of {results.Sum(result => result.Frames)} frames {results.Sum(result => result.MissingFrames)} were not reached and " +
                $"{results.Sum(result => result.ExtraFrames)} only on a wrong guess.";
        }

        private sealed class Result
        {
            public string Fault { get; set; }
            public int Lost { get; private set; }
            public int Ticks { get; private set; }
            public int Waited { get; private set; }
            public int[] Jumps { get; private set; }
            public int Events { get; set; }
            public int FalseEvents { get; set; }
            public int Frames { get; set; }
            public int MissingFrames { get; set; }
            public int ExtraFrames { get; set; }

            public void Take(OnlineMatch match)
            {
                Lost = match.Lost;
                Ticks = match.First.Side.Tick + match.Second.Side.Tick;
                Waited = match.First.Waited + match.Second.Waited;
                Jumps = match.First.Jumps.Zip(match.Second.Jumps, (one, other) => one + other).ToArray();
            }
        }

        /// <summary>Flicks a direction twice right after the start, and then nothing.</summary>
        private sealed class Script : IHands
        {
            private readonly FighterButtons _flick;
            private int _tick;

            public Script(FighterButtons flick) => _flick = flick;

            public FighterInput Press(Match match)
            {
                if (match.Phase != MatchPhase.Fighting) return default;

                _tick++;
                return _tick is 5 or 7 ? new FighterInput(_flick, _flick) : default;
            }
        }
    }
}
