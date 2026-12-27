using System;
using Threnos.Online;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;

namespace Threnos.Services
{
    /// <summary>
    /// The connection to one other device over Unity's relay, which hides the two internet addresses from each other. It can be laid
    /// again while the room goes on: <see cref="Open"/> replaces what was there. Call <see cref="BeginFrame"/> and <see cref="EndFrame"/>
    /// once in every rendered frame.
    /// </summary>
    internal sealed class RelayLine : ILine
    {
        /// <summary>The room decides how long it waits for somebody, and not this.</summary>
        private const int DisconnectMilliseconds = 10 * 60 * 1000;

        /// <summary>What arrives in one frame is kept until a tick asks for it. More only comes after a long pause, and is out of date.</summary>
        private const int MostWaiting = 64;
        private const int MostBytes = 1400;

        private readonly byte[][] _waiting = new byte[MostWaiting][];
        private readonly int[] _lengths = new int[MostWaiting];
        private NetworkDriver _driver;

        /// <summary>Unity's connection takes nothing else.</summary>
        private NativeArray<byte> _native;
        private NetworkConnection _connection;
        private bool _waitsForOther;
        private bool _listens;
        private bool _isConnected;
        private bool _isCut;
        private int _first;
        private int _count;

        public RelayLine()
        {
            for (var i = 0; i < MostWaiting; i++) _waiting[i] = new byte[MostBytes];
        }

        /// <summary>The room is gone for good. A line that is only broken can be laid again.</summary>
        public bool IsGone { private get; set; }

        public bool IsOpen => !IsGone;

        /// <summary>Whether it has to be laid, for the first time or again: the relay forgets a device that is silent for some seconds.</summary>
        public bool IsBroken =>
            !_driver.IsCreated || _isCut || _driver.GetRelayConnectionStatus() == RelayConnectionStatus.AllocationInvalid;

        /// <summary>Counts everything that has ever arrived, so somebody can see whether the other one is still there.</summary>
        public int Arrived { get; private set; }

        /// <param name="waitsForOther">True on the device that opened the room. The other one connects to it.</param>
        public void Open(RelayServerData relay, bool waitsForOther)
        {
            Close();
            _waitsForOther = waitsForOther;
            var settings = new NetworkSettings();
            settings.WithNetworkConfigParameters(disconnectTimeoutMS: DisconnectMilliseconds);
            settings.WithRelayParameters(ref relay);
            _driver = NetworkDriver.Create(settings);
            _native = new NativeArray<byte>(MostBytes, Allocator.Persistent);
            settings.Dispose();
            _isCut = _driver.Bind(NetworkEndpoint.AnyIpv4) != 0;
            if (!_isCut && !waitsForOther) _connection = _driver.Connect(relay.Endpoint);
        }

        /// <summary>Before the ticks of a frame: takes in everything that has arrived.</summary>
        public void BeginFrame()
        {
            if (!_driver.IsCreated) return;

            _driver.ScheduleUpdate().Complete();
            if (_waitsForOther) Accept();
            for (var what = _driver.PopEvent(out var from, out var reader); what != NetworkEvent.Type.Empty;
                 what = _driver.PopEvent(out from, out reader))
            {
                // Somebody who had to connect again leaves their old connection behind.
                if (from != _connection) continue;

                if (what == NetworkEvent.Type.Connect) _isConnected = true;
                else if (what == NetworkEvent.Type.Data) Keep(ref reader);
                else if (what == NetworkEvent.Type.Disconnect) LoseOther();
            }
        }

        /// <summary>After the ticks of a frame: sends what they had to say, instead of keeping it until the next frame.</summary>
        public void EndFrame()
        {
            if (_driver.IsCreated) _driver.ScheduleFlushSend().Complete();
        }

        public void Send(byte[] bytes, int count)
        {
            if (!_isConnected) return;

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

        public void Close()
        {
            if (_driver.IsCreated)
            {
                if (_isConnected) _driver.Disconnect(_connection);
                _driver.ScheduleUpdate().Complete();
                _driver.Dispose();
                _native.Dispose();
            }

            _driver = default;
            _connection = default;
            (_listens, _isConnected, _isCut) = (false, false, false);
        }

        private void Accept()
        {
            if (!_listens)
            {
                if (_driver.GetRelayConnectionStatus() != RelayConnectionStatus.Established) return;

                _listens = true;
                _isCut = _driver.Listen() != 0;
                return;
            }

            // The newest one counts: it is the same friend, who had to connect again.
            for (var next = _driver.Accept(); next.IsCreated; next = _driver.Accept()) (_connection, _isConnected) = (next, true);
        }

        private void LoseOther()
        {
            _isConnected = false;

            // Whoever waits can be reached again on the same line.
            if (!_waitsForOther) _isCut = true;
        }

        private void Keep(ref DataStreamReader reader)
        {
            if (reader.Length == 0 || reader.Length > MostBytes) return;

            // When all places are taken, the oldest one goes: every packet repeats what is still missing.
            if (_count == MostWaiting)
            {
                _first = (_first + 1) % MostWaiting;
                _count--;
            }

            Arrived++;
            var place = (_first + _count++) % MostWaiting;
            _lengths[place] = reader.Length;
            var length = reader.Length;
            reader.ReadBytes(_native.GetSubArray(0, length));
            NativeArray<byte>.Copy(_native, _waiting[place], length);
        }
    }
}
