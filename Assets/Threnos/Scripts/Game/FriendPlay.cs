using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Threnos.Combat;
using Threnos.Online;
using Threnos.Services;
using UnityEngine;

namespace Threnos.Game
{
    /// <summary>
    /// The way into a room and out of it. While nobody fights it also keeps the room going; during a match the
    /// <see cref="TrainingRoom"/> does, because there every tick has to be shown.
    /// </summary>
    internal sealed class FriendPlay
    {
        private readonly IReadOnlyList<PlayableFighter> _fighters;
        private readonly int _arenas;
        private readonly Texts _texts;
        private readonly TickTimer _timer = new TickTimer();
        private Task<IOpenRoom> _entering;
        private IOpenRoom _open;

        public FriendPlay(IReadOnlyList<PlayableFighter> fighters, int arenas, IOnlineRooms rooms, Texts texts)
        {
            _texts = texts;
            _fighters = fighters;
            _arenas = arenas;
            Rooms = rooms;
        }

        /// <summary>Unity's services. Tests put their own in.</summary>
        public IOnlineRooms Rooms { private get; set; }

        /// <summary>Null while there is none.</summary>
        public Room Room { get; private set; }

        /// <summary>What the friend has to type. Null while there is no room.</summary>
        public string Code => _open?.Code;

        /// <summary>Whether a room is being opened or looked for.</summary>
        public bool IsEntering => _entering != null;

        /// <summary>What the player should know, or an empty text.</summary>
        public string Message { get; private set; } = string.Empty;

        /// <summary>From the moment both are ready until the match can be seen.</summary>
        public bool IsGettingReady => Room != null && Room.Stage is RoomStage.Preparing or RoomStage.Prepared;

        /// <summary>The menu is shown, so the player may want to play a friend later.</summary>
        public void SignIn() => Rooms.SignIn();

        /// <summary>The player came to the page for it, so a room may be wanted soon.</summary>
        public void Prepare() => Rooms.Prepare();

        public void Create()
        {
            if (Room == null && !IsEntering) Enter(Rooms.CreateAsync(), "friend.opening");
        }

        public void Join(string code)
        {
            if (Room != null || IsEntering) return;

            Rooms.Forget();
            Enter(Rooms.JoinAsync(code), "friend.looking");
        }

        /// <summary>Out of the room, or no longer into it.</summary>
        public void Leave(string message = "")
        {
            Message = message;
            Rooms.Forget();
            if (IsEntering) CloseWhenOpen(_entering);
            _entering = null;
            if (Room == null) return;

            Room.Leave();
            _open.CloseAsync();
            (_open, Room) = (null, null);
        }

        /// <summary>Call first in every rendered frame.</summary>
        public void BeginFrame()
        {
            if (_entering != null && _entering.IsCompleted) Settle();
            _open?.BeginFrame();
        }

        /// <summary>Call in every rendered frame in which no online match runs.</summary>
        public void Advance(float seconds)
        {
            if (Room == null) return;

            for (var ticks = _timer.Advance(seconds, 1); ticks > 0; ticks--) Room.Pass(default);
        }

        /// <summary>Call last in every rendered frame.</summary>
        public void EndFrame() => _open?.EndFrame();

        public string WordsFor(RoomEnd end) => end switch
        {
            RoomEnd.OtherLeft => _texts["friend.left"],
            RoomEnd.LineLost => _texts["friend.line-lost"],
            RoomEnd.DifferentVersion => _texts["friend.other-version"],
            _ => string.Empty,
        };

        private void Enter(Task<IOpenRoom> entering, string key)
        {
            _entering = entering;
            Message = _texts[key];
        }

        private void Settle()
        {
            var entering = _entering;
            _entering = null;
            if (entering.Exception != null)
            {
                Message = WordsFor(entering.Exception.InnerException);
                Rooms.Prepare();
                return;
            }

            Message = string.Empty;
            _open = entering.Result;
            _timer.Clear();
            Room = new Room(_open.Line, _open.IsCreator, Rules(), _fighters.Count, _arenas);
        }

        private ulong Rules()
        {
            var texts = new List<string> { Application.version };
            foreach (var fighter in _fighters) texts.Add(fighter.File.text);
            return RulesPrint.Of(texts);
        }

        private string WordsFor(Exception exception)
        {
            if (exception is RoomException room)
            {
                switch (room.Problem)
                {
                    case RoomProblem.NoInternet: return _texts["problem.no-internet"];
                    case RoomProblem.NoSuchRoom: return _texts["friend.no-such-room"];
                    case RoomProblem.RoomIsFull: return _texts["friend.room-is-full"];
                    case RoomProblem.TooManyTries: return _texts["friend.too-many-tries"];
                }
            }

            Debug.LogException(exception);
            return _texts["problem.other"];
        }

        /// <summary>The player went back while a room was still being opened. Nobody may find an empty one.</summary>
        private static async void CloseWhenOpen(Task<IOpenRoom> entering)
        {
            try
            {
                var open = await entering;
                await open.CloseAsync();
            }
            catch (RoomException)
            {
                // There is no room, which is what was wanted. The services have logged why.
            }
        }
    }
}
