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

        [UnityTest]
        [Timeout(400000)]
        public IEnumerator TwoGuests_MeetByACode_AndPlayAMatch_WithoutADifference()
        {
            var (one, two) = (new OnlineRooms("test-a"), new OnlineRooms("test-b"));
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
            var mind = MindFile.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "opponent-medium.json").text);
            var creator = new Room(ours.Line, isCreator: true, rules: 7, fighters: 2, arenas: 1, inputDelay: 2);
            var guest = new Room(theirs.Line, isCreator: false, rules: 7, fighters: 2, arenas: 1, inputDelay: 2);
            guest.ChooseFighter(1);
            creator.SayReady();
            guest.SayReady();
            var (creatorMind, guestMind) = (new OpponentMind(mind, 1), new OpponentMind(mind, 2));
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
