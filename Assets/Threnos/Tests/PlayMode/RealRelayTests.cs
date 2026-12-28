// It reads the fighters' files without the scene, which only works in the Editor.
#if UNITY_EDITOR
using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using Threnos.Combat;
using Threnos.Game;
using Threnos.Online;
using Threnos.Services;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Threnos.Tests
{
    /// <summary>
    /// Two guests on this computer meet over Unity's real services and play over the real relay. It needs the internet and uses a little of
    /// what is free each month, so it runs only when asked for by name: <c>-testFilter Threnos.Tests.RealRelayTests</c>.
    /// </summary>
    [Explicit]
    public sealed class RealRelayTests
    {
        private const string Data = "Assets/Threnos/Data/";
        private const float MostSeconds = 240f;
        private const float AwaySeconds = 16f;
        private const float MostSecondsToMend = 25f;

        [UnityTest]
        [Timeout(400000)]
        public IEnumerator TwoGuests_MeetByACode_AndPlayAMatch_WithoutADifference()
        {
            var (one, two) = (new OnlineRooms("test-a", TestContext.WriteLine), new OnlineRooms("test-b"));
            var opening = one.CreateAsync();
            yield return Until(opening);
            var ours = opening.Result;
            Assert.That(ours.Code, Has.Length.EqualTo(RoomCode.Length));
            Assert.That(ours.IsCreator, Is.True);

            // The room has to stay awake while the friend is on the way.
            var entering = two.JoinAsync(ours.Code);
            while (!entering.IsCompleted)
            {
                ours.BeginFrame();
                ours.EndFrame();
                yield return null;
            }

            yield return Until(entering);
            var theirs = entering.Result;
            Assert.That(theirs.IsCreator, Is.False);

            var fighter = FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "marrow-quill.json").text);
            var other = FighterFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "bako-thorne.json").text);
            var creator = new Room(ours.Line, isCreator: true, rules: 7, fighters: 2, arenas: 1);
            var guest = new Room(theirs.Line, isCreator: false, rules: 7, fighters: 2, arenas: 1);
            guest.ChooseFighter(1);
            creator.SayReady();
            guest.SayReady();
            var (creatorMind, guestMind) = (new OpponentMind(MindOf("marrow-quill"), 1), new OpponentMind(MindOf("bako-thorne"), 2));
            var (creatorRound, guestRound) = (0, 0);
            var timer = new TickTimer();
            var (jumps, start) = (0, Time.realtimeSinceStartup);
            while (creator.Side == null || guest.Side == null || !creator.Side.IsOver || !guest.Side.IsOver)
            {
                Assert.That((creator.End, guest.End), Is.EqualTo((RoomEnd.None, RoomEnd.None)));
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(MostSeconds), "It never ended.");
                ours.BeginFrame();
                theirs.BeginFrame();
                for (var ticks = timer.Advance(Time.unscaledDeltaTime, 1); ticks > 0; ticks--)
                {
                    if (creator.Stage == RoomStage.Preparing) creator.SayPrepared(fighter, other);
                    if (guest.Stage == RoomStage.Preparing) guest.SayPrepared(other, fighter);
                    creator.Pass(Decide(creator, creatorMind, ref creatorRound));
                    guest.Pass(Decide(guest, guestMind, ref guestRound));
                    if (creator.Side?.TicksPlayedAgain > 0) jumps++;
                }

                ours.EndFrame();
                theirs.EndFrame();
                yield return null;
            }

            var side = creator.Side;
            var seconds = side.Tick / (float)CombatClock.TicksPerSecond;
            TestContext.WriteLine(
                $"{seconds:F0} s, {side.RoundTrip * 1000 / CombatClock.TicksPerSecond} ms there and back, {jumps / seconds:F1} jumps a second, " +
                $"sent {creator.BytesSent / seconds:F0} bytes in {creator.PacketsSent / seconds:F0} packets a second, " +
                $"{creator.PacketsReceived} of {guest.PacketsSent} packets arrived.");
            Assert.That(side.Agreement.IsBroken || guest.Side.Agreement.IsBroken, Is.False);
            Assert.That(side.Agreement.LastEqualTick, Is.GreaterThan(side.Tick - 5 * Agreement.TicksBetweenChecks));
            Assert.That(side.Match.FighterRounds, Is.EqualTo(guest.Side.Match.OpponentRounds));

            // Unity's rooms sometimes hear of the same change twice while they close, and log the second time as an error.
            LogAssert.ignoreFailingMessages = true;
            yield return Until(theirs.CloseAsync());
            yield return Until(ours.CloseAsync());
            var late = two.JoinAsync(ours.Code);
            yield return new WaitUntil(() => late.IsCompleted);
            Assert.That(late.Exception?.InnerException, Is.TypeOf<RoomException>());
            Assert.That(((RoomException)late.Exception.InnerException).Problem, Is.EqualTo(RoomProblem.NoSuchRoom));
        }

        /// <summary>The code is there before Unity's side of the room is. Somebody who goes back in between must not leave a room behind.</summary>
        [UnityTest]
        [Timeout(60000)]
        public IEnumerator ARoomThatIsLeftAtOnce_IsGone()
        {
            LogAssert.ignoreFailingMessages = true;
            var (one, two) = (new OnlineRooms("test-e", TestContext.WriteLine), new OnlineRooms("test-f"));
            var opening = one.CreateAsync();
            yield return Until(opening);
            yield return Until(opening.Result.CloseAsync());
            var late = two.JoinAsync(opening.Result.Code);
            yield return new WaitUntil(() => late.IsCompleted);
            Assert.That((late.Exception?.InnerException as RoomException)?.Problem, Is.EqualTo(RoomProblem.NoSuchRoom));
        }

        /// <summary>The relay forgets a phone in which another app is in front for about ten seconds. The room must live on.</summary>
        [UnityTest]
        [Timeout(200000)]
        public IEnumerator AfterBothWereAway_TheLineIsLaidAgain_AndTheRoomGoesOn()
        {
            // The relay says that it has forgotten somebody, and Unity logs that as an error.
            LogAssert.ignoreFailingMessages = true;
            var (one, two) = (new OnlineRooms("test-c"), new OnlineRooms("test-d"));
            one.Prepare();
            yield return new WaitForSecondsRealtime(8f);
            var start = Time.realtimeSinceStartup;
            var opening = one.CreateAsync();
            yield return Until(opening);
            var ours = opening.Result;
            Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(3f), "It was prepared.");
            TestContext.WriteLine($"Opened after {Time.realtimeSinceStartup - start:F1} s.");
            var creator = new Room(ours.Line, isCreator: true, rules: 7, fighters: 2, arenas: 1);
            yield return Keep(5f, (ours, creator));

            // Alone, while the code is sent with another app.
            yield return new WaitForSecondsRealtime(AwaySeconds);
            var entering = two.JoinAsync(ours.Code);
            while (!entering.IsCompleted) yield return Keep(0f, (ours, creator));
            yield return Until(entering);
            var theirs = entering.Result;
            var guest = new Room(theirs.Line, isCreator: false, rules: 7, fighters: 2, arenas: 1);
            start = Time.realtimeSinceStartup;
            while (!creator.HasOther || !guest.HasOther) yield return KeepBoth("They never met.");
            TestContext.WriteLine($"Met {Time.realtimeSinceStartup - start:F1} s after the friend had entered.");

            yield return new WaitForSecondsRealtime(AwaySeconds);
            var heard = (creator.PacketsReceived, guest.PacketsReceived);
            start = Time.realtimeSinceStartup;
            while (creator.PacketsReceived < heard.Item1 + 20 || guest.PacketsReceived < heard.Item2 + 20)
                yield return KeepBoth("They never heard of each other again.");
            TestContext.WriteLine($"Together again after {Time.realtimeSinceStartup - start:F1} s.");
            Assert.That((creator.End, guest.End), Is.EqualTo((RoomEnd.None, RoomEnd.None)));
            yield return Until(theirs.CloseAsync());
            yield return Until(ours.CloseAsync());

            IEnumerator KeepBoth(string fault)
            {
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(MostSecondsToMend), fault);
                yield return Keep(0f, (ours, creator), (theirs, guest));
            }
        }

        /// <summary>Lets rooms go on for a while, or for one frame.</summary>
        private static IEnumerator Keep(float seconds, params (IOpenRoom Open, Room Room)[] rooms)
        {
            var end = Time.realtimeSinceStartup + seconds;
            do
            {
                foreach (var (open, room) in rooms)
                {
                    open.BeginFrame();
                    room.Pass(default);
                    open.EndFrame();
                }

                yield return null;
            }
            while (Time.realtimeSinceStartup < end);
        }

        private static MindData MindOf(string fighter) => MindFile.Parse(
            AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "opponent-medium.json").text,
            AssetDatabase.LoadAssetAtPath<TextAsset>(Data + $"Habits/{fighter}.json").text);

        private static FighterInput Decide(Room room, OpponentMind mind, ref int round)
        {
            if (room.Side == null) return default;

            var match = room.Side.Match;
            if (match.Round != round) mind.Forget(match.Fight.Fighter);
            round = match.Round;
            return match.Phase == MatchPhase.Fighting ? mind.Decide(match.Fight.Fighter) : default;
        }

        private static IEnumerator Until(Task task)
        {
            yield return new WaitUntil(() => task.IsCompleted);
            Assert.That(task.Exception, Is.Null);
        }
    }
}
#endif
