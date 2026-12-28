using System.Linq;
using Threnos.Combat;
using Threnos.Game;
using Threnos.Online;
using UnityEngine;

namespace Threnos.Tests
{
    /// <summary>The other device: only its half of the room and of the match, without a picture.</summary>
    internal sealed class MadeUpFriend : MonoBehaviour
    {
        private readonly TickTimer _timer = new TickTimer();
        private FighterData[] _fighters;
        private MindData[] _minds;
        private OpponentMind _mind;
        private int _round;

        public Room Room { get; private set; }

        /// <param name="fights">False: the friend stands still.</param>
        public static MadeUpFriend Create(ILine line, bool isCreator, TrainingRoom room, int arenas, bool fights)
        {
            var friend = new GameObject("Made-up friend").AddComponent<MadeUpFriend>();

            // It would go away with the arena that is here now.
            DontDestroyOnLoad(friend.gameObject);
            var texts = room.Fighters.Select(fighter => fighter.File.text).ToArray();
            friend._fighters = texts.Select(FighterFile.Parse).ToArray();
            friend.Room = new Room(
                line, isCreator, RulesPrint.Of(texts.Prepend(Application.version)), texts.Length, arenas);
            if (fights) friend._minds = texts.Select((_, fighter) => room.MindOf(fighter)).ToArray();
            return friend;
        }

        private void Update()
        {
            for (var ticks = _timer.Advance(Time.unscaledDeltaTime, 1); ticks > 0; ticks--)
            {
                if (Room.Stage == RoomStage.Preparing)
                    Room.SayPrepared(_fighters[Room.MatchFighter], _fighters[Room.MatchOtherFighter]);
                Room.Pass(Decide());
            }
        }

        private FighterInput Decide()
        {
            if (_minds == null || Room.Side == null) return default;

            var match = Room.Side.Match;
            _mind ??= new OpponentMind(_minds[Room.MatchFighter], 5);
            if (match.Round != _round) _mind.Forget(match.Fight.Fighter);
            _round = match.Round;
            return match.Phase == MatchPhase.Fighting ? _mind.Decide(match.Fight.Fighter) : default;
        }
    }
}
