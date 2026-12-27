using System;
using System.Threading;
using System.Threading.Tasks;
using Threnos.Online;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace Threnos.Services
{
    /// <summary>
    /// The connection to one other device over Unity's relay, which hides the two internet addresses from each other. Unity's room calls
    /// <see cref="StartAsync(NetworkConfiguration, CancellationToken)"/> when it knows the way. From then on call <see cref="BeginFrame"/>
    /// and <see cref="EndFrame"/> once in every rendered frame.
    /// </summary>
    internal sealed class RelayLine : INetworkHandler, ILine
    {
        /// <summary>A little more than a room waits for a word, so that the room decides and not this.</summary>
        private const int DisconnectMilliseconds = 12000;
        private const float MostStartSeconds = 15f;

        /// <summary>What arrives in one frame is kept until a tick asks for it. More only comes after a long pause, and is out of date.</summary>
        private const int MostWaiting = 64;
        private const int MostBytes = 1400;

        private readonly byte[][] _waiting = new byte[MostWaiting][];
        private readonly int[] _lengths = new int[MostWaiting];
        private NetworkDriver _driver;

        /// <summary>Unity's connection takes nothing else.</summary>
        private NativeArray<byte> _native;
        private NetworkConnection _connection;
        private bool _listens;
        private bool _isConnected;
        private bool _isCut;
        private int _first;
        private int _count;

        public RelayLine()
        {
            for (var i = 0; i < MostWaiting; i++) _waiting[i] = new byte[MostBytes];
        }

        public bool IsOpen => _driver.IsCreated && !_isCut;

        public Task StartAsync(NetworkConfiguration configuration) => StartAsync(configuration, CancellationToken.None);

        public async Task StartAsync(NetworkConfiguration configuration, CancellationToken cancellationToken)
        {
            Stop();
            _listens = configuration.Role != NetworkRole.Client;
            var relay = configuration.RelayServerData;
            var settings = new NetworkSettings();
            settings.WithNetworkConfigParameters(disconnectTimeoutMS: DisconnectMilliseconds);
            settings.WithRelayParameters(ref relay);
            _driver = NetworkDriver.Create(settings);
            _native = new NativeArray<byte>(MostBytes, Allocator.Persistent);
            settings.Dispose();
            try
            {
                Require(_driver.Bind(NetworkEndpoint.AnyIpv4) == 0, "No way out to the internet.");
                if (!_listens) _connection = _driver.Connect(relay.Endpoint);
                await UntilStarted(cancellationToken);
                if (_listens) Require(_driver.Listen() == 0, "Nobody could connect.");
            }
            catch
            {
                Stop();
                throw;
            }
        }

        public Task StopAsync()
        {
            Stop();
            return Task.CompletedTask;
        }

        /// <summary>Before the ticks of a frame: takes in everything that has arrived.</summary>
        public void BeginFrame()
        {
            if (!_driver.IsCreated) return;

            _driver.ScheduleUpdate().Complete();
            if (_listens && _driver.GetRelayConnectionStatus() == RelayConnectionStatus.AllocationInvalid) _isCut = true;
            if (_listens && !_connection.IsCreated)
            {
                _connection = _driver.Accept();
                _isConnected = _connection.IsCreated;
            }

            if (!_connection.IsCreated) return;

            for (var what = Next(out var reader); what != NetworkEvent.Type.Empty; what = Next(out reader))
            {
                if (what == NetworkEvent.Type.Connect) _isConnected = true;
                else if (what == NetworkEvent.Type.Disconnect) _isCut = true;
                else if (what == NetworkEvent.Type.Data) Keep(ref reader);
            }
        }

        /// <summary>After the ticks of a frame: sends what they had to say, instead of keeping it until the next frame.</summary>
        public void EndFrame()
        {
            if (_driver.IsCreated) _driver.ScheduleFlushSend().Complete();
        }

        public void Send(byte[] bytes, int count)
        {
            if (!IsOpen || !_isConnected) return;

            // When it cannot be sent, it is lost like any other packet, and the next one says it again.
            if (_driver.BeginSend(_connection, out var writer, count) != 0) return;

            NativeArray<byte>.Copy(bytes, _native, count);
            writer.WriteBytes(_native.GetSubArray(0, count));
            _driver.EndSend(writer);
        }

        public int Receive(byte[] into)
        {
            while (_count > 0)
            {
                var length = _lengths[_first];
                var bytes = _waiting[_first];
                _first = (_first + 1) % MostWaiting;
                _count--;
                if (length > into.Length) continue;

                Buffer.BlockCopy(bytes, 0, into, 0, length);
                return length;
            }

            return 0;
        }

        private NetworkEvent.Type Next(out DataStreamReader reader) =>
            _driver.PopEventForConnection(_connection, out reader);

        private void Keep(ref DataStreamReader reader)
        {
            if (reader.Length == 0 || reader.Length > MostBytes) return;

            // When all places are taken, the oldest one goes: every packet repeats what is still missing.
            if (_count == MostWaiting)
            {
                _first = (_first + 1) % MostWaiting;
                _count--;
            }

            var place = (_first + _count++) % MostWaiting;
            _lengths[place] = reader.Length;
            var length = reader.Length;
            reader.ReadBytes(_native.GetSubArray(0, length));
            NativeArray<byte>.Copy(_native, _waiting[place], length);
        }

        private async Task UntilStarted(CancellationToken cancellationToken)
        {
            var end = Time.realtimeSinceStartup + MostStartSeconds;
            while (true)
            {
                BeginFrame();
                if (_listens ? _driver.GetRelayConnectionStatus() == RelayConnectionStatus.Established : _isConnected) return;

                Require(!_isCut && Time.realtimeSinceStartup < end, "The relay does not answer.");
                await Awaitable.NextFrameAsync(cancellationToken);
                Require(_driver.IsCreated, "It was stopped.");
            }
        }

        private void Stop()
        {
            if (_driver.IsCreated)
            {
                if (_isConnected && !_isCut) _driver.Disconnect(_connection);
                _driver.ScheduleUpdate().Complete();
                _driver.Dispose();
                _native.Dispose();
            }

            _driver = default;
            _connection = default;
            (_isConnected, _isCut) = (false, false);
            (_first, _count) = (0, 0);
        }

        private static void Require(bool isFine, string otherwise)
        {
            if (!isFine) throw new SessionException(otherwise, SessionError.NetworkSetupFailed, null);
        }
    }
}
