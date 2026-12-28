using System;
using System.Threading.Tasks;
using Threnos.Online;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using Unity.Services.Relay;
using UnityEngine;

namespace Threnos.Services
{
    /// <summary>
    /// A room at Unity's services. The room itself lasts, but the relay forgets a phone after about ten seconds in which another app was in
    /// front. So whoever opened the room reserves a new place on the relay then, writes its code into the room, and the friend follows.
    /// </summary>
    internal sealed class OpenRoom : IOpenRoom
    {
        /// <summary>Where the code of the relay is written in the room.</summary>
        private const string LineKey = "line";

        /// <summary>Unity refuses those who ask more often than about once a second.</summary>
        private const float SecondsBetweenTries = 3f;

        /// <summary>After so long without a word, a phone looks whether the other one has laid a new line.</summary>
        private const float SilentSeconds = 3f;

        /// <summary>Once Unity has noticed that a phone was away or changed its network, it puts them out of the room two minutes later, also
        /// when they are long back. Only an own word that they are here stops that.</summary>
        private const float SecondsBetweenSigns = 30f;

        private readonly string _id;
        private readonly Func<Task<ISession>> _enter;
        private readonly IRelayService _relay;
        private readonly ILobbyService _lobbies;
        private readonly Func<Task<string>> _region;
        private readonly StepTimes _times;
        private readonly RelayLine _line = new RelayLine();

        /// <summary>Unity's side of the room, which says when something in it changes. Null for the first seconds: the code can be shown
        /// before, and nothing else is needed until a friend comes.</summary>
        private ISession _session;
        private Task _entering;

        /// <summary>The code of the relay that the line leads to, and the one that is written in the room.</summary>
        private string _laid;
        private string _written;

        /// <summary>Whether this phone laid the line, so the friend connects to it.</summary>
        private bool _isOwnLine;
        private bool _isMending;
        private bool _isClosed;

        /// <summary>Unity's room is gone. As long as the line holds, the two can go on without it.</summary>
        private bool _isOut;
        private float _nextSign;
        private float _nextTry;
        private int _arrived;
        private float _lastArrival;

        /// <param name="enter">Gets Unity's side of the room. It is asked again if that failed.</param>
        /// <param name="region">Says which relay is the nearest.</param>
        internal OpenRoom(
            string id, string code, bool isCreator, Func<Task<ISession>> enter, IRelayService relay, ILobbyService lobbies,
            Func<Task<string>> region, StepTimes times)
        {
            _id = id;
            _enter = enter;
            _relay = relay;
            _lobbies = lobbies;
            _nextSign = Time.realtimeSinceStartup + SecondsBetweenSigns;
            _region = region;
            _times = times;
            Code = code;
            IsCreator = isCreator;
            _nextTry = Time.realtimeSinceStartup + SecondsBetweenTries;
            _entering = EnterAsync();
        }

        public string Code { get; }

        public bool IsCreator { get; }

        public ILine Line => _line;

        public void BeginFrame()
        {
            _line.BeginFrame();
            var now = Time.realtimeSinceStartup;
            if (_line.Arrived != _arrived) (_arrived, _lastArrival) = (_line.Arrived, now);
            if (_isClosed) return;

            if (_isOut)
            {
                if (_line.IsBroken || now - _lastArrival > SilentSeconds) _line.IsGone = true;
                return;
            }

            if (now >= _nextSign)
            {
                _nextSign = now + SecondsBetweenSigns;
                SayHere();
            }

            if (_isMending || !_entering.IsCompleted || now < _nextTry || (_session != null && !NeedsMending(now))) return;

            _nextTry = now + SecondsBetweenTries;
            if (_session == null) _entering = EnterAsync();
            else Mend();
        }

        private bool NeedsMending(float now)
        {
            var isSilent = now - _lastArrival > SilentSeconds;
            if (_isOwnLine) return _line.IsBroken || _written != _laid || (_arrived > 0 && isSilent);

            // Right after the room was opened its line is not there yet. The room says when it is.
            if (_laid == null) return IsCreator || _session.Properties.ContainsKey(LineKey);
            return _line.IsBroken || isSilent;
        }

        public void EndFrame() => _line.EndFrame();

        /// <summary>Whoever opened the room closes it, so the code no longer works.</summary>
        public async Task CloseAsync()
        {
            // What was just said must still get out.
            _line.EndFrame();
            _isClosed = true;
            _line.Close();

            // It never fails. Unity would go on with a room that was deleted while it was still being entered.
            await _entering;
            if (_session != null)
            {
                _session.Deleted -= LoseRoom;
                _session.RemovedFromSession -= LoseRoom;
            }

            if (_isOut) return;

            try
            {
                if (_session == null) await _lobbies.DeleteLobbyAsync(_id);
                else if (_session.IsHost) await _session.AsHost().DeleteAsync();
                else await _session.LeaveAsync();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"The room was not closed properly: {exception.Message}");
            }
        }

        private void LoseRoom()
        {
            _isOut = true;

            // It was opened in advance and never shown, so there is no line that could hold.
            if (_laid == null) _line.IsGone = true;
        }

        private async Task EnterAsync()
        {
            try
            {
                var session = await _times.Take("Unity's side of the room", _enter());
                session.Deleted += LoseRoom;
                session.RemovedFromSession += LoseRoom;
                _session = session;

                // The line can be laid at once.
                _nextTry = 0f;
            }
            catch (Exception exception) when (exception is SessionException or RequestFailedException)
            {
                // It is tried again. If the room is gone, there is nothing to enter.
                Debug.LogWarning($"The room was not entered yet: {exception.GetType().Name}: {exception.Message}");
                if (IsRoomGone(exception)) LoseRoom();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static bool IsRoomGone(Exception exception) =>
            exception is SessionException { Error: SessionError.SessionNotFound or SessionError.SessionDeleted };

        private async void SayHere()
        {
            try
            {
                await _lobbies.ReconnectToLobbyAsync(_id);
            }
            catch (RequestFailedException exception)
            {
                // The next one is soon enough.
                if (!_isClosed && !_isOut) Debug.LogWarning($"The room did not hear that this phone is here: {exception.Message}");
            }
        }

        private async void Mend()
        {
            _isMending = true;
            try
            {
                // The room says by itself when something in it changes, but not to a phone that was away.
                if (_laid != null) await _session.RefreshAsync();
                if (_isClosed) return;

                // Unity gives the room to the friend when whoever opened it is away for long.
                if (_session.IsHost) await LayAsync();
                else await FollowAsync();
            }
            catch (Exception exception) when (exception is SessionException or RequestFailedException)
            {
                // It is tried again. If the room is gone, nobody needs a line to it.
                Debug.LogWarning($"The line could not be laid yet: {exception.GetType().Name}: {exception.Message}");
                if (IsRoomGone(exception)) LoseRoom();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                _isMending = false;
            }
        }

        private async Task LayAsync()
        {
            if (_line.IsBroken || !_isOwnLine)
            {
                var place = await _times.Take("Laying the line", RelayPlace.ReserveAsync(_relay, await _region()));
                if (_isClosed) return;

                _line.Open(place.Data, waitsForOther: true);
                (_laid, _isOwnLine) = (place.Code, true);
            }

            if (_written == _laid) return;

            var room = _session.AsHost();
            var code = _laid;
            room.SetProperty(LineKey, new SessionProperty(code, VisibilityPropertyOptions.Member));
            await room.SavePropertiesAsync();
            _written = code;
        }

        private async Task FollowAsync()
        {
            if (!_session.Properties.TryGetValue(LineKey, out var written)) return;
            if (written.Value == _laid && !_line.IsBroken) return;

            var place = await _times.Take("Following the line", RelayPlace.FindAsync(_relay, written.Value));
            if (_isClosed) return;

            _line.Open(place.Data, waitsForOther: false);
            (_laid, _isOwnLine, _lastArrival) = (place.Code, false, Time.realtimeSinceStartup);
        }
    }
}
