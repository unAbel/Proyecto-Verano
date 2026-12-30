using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Multiplayer;

namespace ChainFall.Multiplayer
{
    internal sealed class RelayConnection : INetworkHandler, IDisposable
    {
        private NetworkDriver _driver;
        private NetworkPipeline _pipeline;
        private NetworkConnection _peer;
        private readonly Queue<byte[]> _pending = new();
        private bool _disposed;
        private bool _listening;
        private NetworkEndpoint _endpoint;

        public void Retry()
        {
            if (!_driver.IsCreated || !Lost) return;
            Lost = false;
            if (!_listening) _peer = _driver.Connect(_endpoint);
        }

        public bool Connected { get; private set; }
        public bool Lost { get; private set; }

        public Task StartAsync(NetworkConfiguration configuration) => StartAsync(configuration, CancellationToken.None);

        public Task StartAsync(NetworkConfiguration configuration, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_disposed || _driver.IsCreated)
                throw new InvalidOperationException("Relay driver already released or running.");
            _listening = configuration.Role != NetworkRole.Client;
            // MPS 2.5.1 pasa la asignación de ambos roles por RelayServerData sin Netcode for Entities.
            var relay = configuration.RelayServerData;
            if (relay.IsSecure == 0 || !relay.Endpoint.IsValid)
                throw new InvalidOperationException("Expected a valid DTLS Relay endpoint.");
            var settings = new NetworkSettings();
            try
            {
                settings.WithRelayParameters(ref relay);
                _driver = NetworkDriver.Create(settings);
            }
            finally { settings.Dispose(); }
            _pipeline = _driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
            if (_listening)
            {
                if (_driver.Bind(NetworkEndpoint.AnyIpv4) != 0 || _driver.Listen() != 0)
                    throw new InvalidOperationException("Relay bind failed.");
            }
            else
                _peer = _driver.Connect(_endpoint = relay.Endpoint);
            Lost = false;
            return Task.CompletedTask;
        }

        public void Send(byte[] message)
        {
            if (message.Length > 1000 || _pending.Count >= 256)
                throw new InvalidOperationException("Relay send limit exceeded.");
            _pending.Enqueue(message);
        }

        public void Pump(Action<byte[]> receive)
        {
            if (!_driver.IsCreated)
                return;
            _driver.ScheduleUpdate().Complete();
            if (_listening && !_peer.IsCreated && !Lost)
            {
                _peer = _driver.Accept();
                Connected = _peer.IsCreated;
            }
            if (!_peer.IsCreated)
                return;
            while (true)
            {
                var kind = _driver.PopEventForConnection(_peer, out var data);
                if (kind == NetworkEvent.Type.Empty)
                    break;
                if (kind == NetworkEvent.Type.Connect)
                    Connected = true;
                if (kind == NetworkEvent.Type.Disconnect)
                {
                    Lost = true;
                    Connected = false;
                    _peer = default;
                    _pending.Clear();
                    return;
                }
                if (kind != NetworkEvent.Type.Data || data.Length is < 1 or > 1000)
                    continue;
                var message = new byte[data.Length];
                for (var i = 0; i < message.Length; i++)
                    message[i] = data.ReadByte();
                receive(message);
            }
            while (Connected && _pending.Count > 0 && _driver.BeginSend(_pipeline, _peer, out var stream) == 0)
            {
                foreach (var value in _pending.Peek())
                    stream.WriteByte(value);
                if (_driver.EndSend(stream) < 0)
                    break;
                _pending.Dequeue();
            }
        }

        public Task StopAsync()
        {
            if (_driver.IsCreated)
                _driver.Dispose();
            _peer = default;
            Lost = true;
            Connected = false;
            _pending.Clear();
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            _disposed = true;
            StopAsync();
        }
    }
}
