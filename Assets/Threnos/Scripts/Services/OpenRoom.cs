using System;
using System.Threading.Tasks;
using Threnos.Online;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace Threnos.Services
{
    /// <summary>A room at Unity's services.</summary>
    internal sealed class OpenRoom : IOpenRoom
    {
        private readonly ISession _session;
        private readonly RelayLine _line;

        internal OpenRoom(ISession session, RelayLine line)
        {
            _session = session;
            _line = line;
            Code = session.Code;
            IsCreator = session.IsHost;
        }

        public string Code { get; }

        public bool IsCreator { get; }

        public ILine Line => _line;

        public void BeginFrame() => _line.BeginFrame();

        public void EndFrame() => _line.EndFrame();

        /// <summary>Whoever opened the room closes it, so the code no longer works.</summary>
        public async Task CloseAsync()
        {
            // What was just said must still get out.
            _line.EndFrame();
            try
            {
                if (IsCreator) await _session.AsHost().DeleteAsync();
                else await _session.LeaveAsync();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"The room was not closed properly: {exception.Message}");
            }

            await _line.StopAsync();
        }
    }
}
