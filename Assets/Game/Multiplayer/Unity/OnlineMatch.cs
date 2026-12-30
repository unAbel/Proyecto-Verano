using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace ChainFall.Multiplayer
{
    public enum RoomAction { Create, Join, Search }

    public sealed class OnlineMatch
    {
        private enum Message : byte { Hello = 10, Prepare, Ready, Start, Vote, Leave, Recover, Chunk, End, Alive, Verified, Recovered, ResultAck }
        private readonly RelayConnection _connection = new();
        private readonly CancellationTokenSource _lifetime = new();
        private readonly PuzzleConfig _config;
        private readonly GarbageDeliverySettings _delivery;
        private readonly byte[] _nonce = Guid.NewGuid().ToByteArray();
        private readonly byte[] _rules;
        private ISession _session;
        private bool _host;
        private bool _helloSent;
        private bool _verified;
        private bool _localVote;
        private bool _remoteVote;
        private byte[] _proof;
        private int _generation;
        private int _seed;
        private double _deadline;
        private double _lastPacket;
        private double _heartbeat;
        private double _startAt = double.PositiveInfinity;
        private HostTickClock _clock;
        private MemoryStream _recovery;
        private int _recoveries;
        private int _retries;
        private bool _clientVerified;
        private bool _resuming;
        private bool _sendSnapshot;
        private bool _awaitingRecovery;
        private bool _resultAcknowledged;
        private double _preparedAt;
        private double _transitionDeadline = double.PositiveInfinity;
        private string _rivalId;
        private Task _lockRoom;
        private Task<MatchAuthority> _restoring;
        private Task _opening;
        private Task _closing;

        public CompetitiveChannel Channel { get; private set; }
        public string Status { get; private set; } = "Conectando…";
        public bool Interrupted { get; private set; }
        public bool CanPlay => !Interrupted && _verified && !_resuming && !_awaitingRecovery && Channel != null && Now >= _startAt && !Channel.NeedsRecovery;
        private static double Now => Time.realtimeSinceStartupAsDouble;

        public OnlineMatch(PuzzleConfig config, GarbageDeliverySettings delivery)
        {
            _config = config;
            _delivery = delivery;
            _rules = MatchAuthority.RulesHash(config, delivery);
        }

        private static string Digest(byte[] bytes)
        {
            using var hash = SHA256.Create();
            return Convert.ToBase64String(hash.ComputeHash(bytes));
        }

        public void Open(RoomAction action, string code)
        {
            if (_opening != null)
                throw new InvalidOperationException("Session already started.");
            _deadline = Now + 60;
            _opening = OpenAsync(action, code, _lifetime.Token);
        }

        private async Task OpenAsync(RoomAction action, string code, CancellationToken token)
        {
            try
            {
                await UnityServices.InitializeAsync();
                token.ThrowIfCancellationRequested();
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                token.ThrowIfCancellationRequested();
                var service = MultiplayerService.Instance;
                var players = new Dictionary<string, PlayerProperty>
                {
                    ["proof"] = new(Digest(_nonce), VisibilityPropertyOptions.Member)
                };
                var network = new NetworkOptions { RelayProtocol = RelayProtocol.DTLS };
                if (action == RoomAction.Join)
                {
                    var join = new JoinSessionOptions { PlayerProperties = players }
                        .WithNetworkOptions(network).WithNetworkHandler(_connection);
                    _session = await service.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant(), join, token);
                }
                else
                {
                    var key = "CF1-" + Convert.ToBase64String(_rules);
                    var options = new SessionOptions
                    {
                        MaxPlayers = 2, IsPrivate = action == RoomAction.Create, PlayerProperties = players,
                        SessionProperties = new Dictionary<string, SessionProperty>
                        {
                            ["rules"] = new(key, VisibilityPropertyOptions.Public, PropertyIndex.String1)
                        }
                    }.WithRelayNetwork().WithNetworkOptions(network).WithNetworkHandler(_connection);
                    if (action == RoomAction.Create)
                        _session = await service.CreateSessionAsync(options, token);
                    else
                    {
                        Status = "Buscando rival…";
                        var quick = new QuickJoinOptions
                        {
                            CreateSession = true,
                            Timeout = TimeSpan.FromMilliseconds(2500 + _nonce[0] * 12),
                            Filters = new List<FilterOption>
                            {
                                new(FilterField.AvailableSlots, "1", FilterOperation.GreaterOrEqual),
                                new(FilterField.StringIndex1, key, FilterOperation.Equal)
                            }
                        };
                        _session = await service.MatchmakeSessionAsync(quick, options, token);
                        _host = _session.IsHost;
                        if (_host && _session.PlayerCount == 1)
                            await ResolveCompetingRooms(quick.Filters, players, network, token);
                    }
                }
                _host = _session.IsHost;
                token.ThrowIfCancellationRequested();
                Status = action == RoomAction.Search ? "Esperando rival…" : "Sala  " + _session.Code;
                _deadline = Now + (action == RoomAction.Search ? 55 : 180);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception error)
            {
                Debug.LogWarning($"Online session failed ({error.GetType().Name}).");
                Fail("No se pudo conectar");
            }
        }

        // Solo una consulta de desempate. La sala de menor ID conserva el rol de Host.
        private async Task ResolveCompetingRooms(List<FilterOption> filters, Dictionary<string, PlayerProperty> players,
            NetworkOptions network, CancellationToken token)
        {
            await Task.Delay(1700, token);
            if (_session.PlayerCount != 1 || _connection.Connected)
                return;
            var service = MultiplayerService.Instance;
            var results = await service.QuerySessionsAsync(new QuerySessionsOptions { FilterOptions = filters, Count = 10 }, token);
            var target = results.Sessions.Where(room => !room.IsLocked && room.MaxPlayers == 2 &&
                    string.CompareOrdinal(room.Id, _session.Id) < 0)
                .OrderBy(room => room.Id, StringComparer.Ordinal).FirstOrDefault();
            if (target == null || _session.PlayerCount != 1 || _connection.Connected)
                return;
            var room = _session.AsHost();
            room.IsLocked = true;
            await room.SavePropertiesAsync();
            await _session.RefreshAsync();
            token.ThrowIfCancellationRequested();
            if (_session.PlayerCount != 1 || _connection.Connected)
                return;
            await room.DeleteAsync();
            _session = null;
            token.ThrowIfCancellationRequested();
            var join = new JoinSessionOptions { PlayerProperties = players }
                .WithNetworkOptions(network).WithNetworkHandler(_connection);
            _session = await service.JoinSessionByIdAsync(target.Id, join, token);
        }

        public void Update()
        {
            if (Interrupted || _lifetime.IsCancellationRequested)
                return;
            try
            {
                if ((!_verified && Now > _deadline) || Now > _transitionDeadline)
                {
                    Fail(_resuming && _host && _session?.IsHost == true ? "Victoria por desconexión" : "Tiempo agotado");
                    return;
                }
                if (_session == null) return;
                _connection.Pump(Receive);
                if (!_opening.IsCompleted || Interrupted)
                    return;
                if (_connection.Lost && Channel != null && _restoring == null && !Channel.Match.VersusResult.HasValue && _retries < 2)
                {
                    _retries++;
                    if (!_resuming) _transitionDeadline = Now + 15;
                    _resuming = true;
                    _verified = _clientVerified = _helloSent = false;
                    _proof = null;
                    _deadline = _transitionDeadline;
                    _recovery?.Dispose();
                    _recovery = null;
                    _connection.Retry();
                    Status = "Reconectando…";
                    return;
                }
                if (_connection.Lost || _session.IsHost != _host || (_verified && Now - _lastPacket > 15))
                {
                    Fail(_host && Channel != null && _session.IsHost && !Channel.Match.VersusResult.HasValue
                        ? "Victoria por desconexión" : "Partida interrumpida");
                    return;
                }
                if (!_helloSent && _connection.Connected)
                {
                    _helloSent = true;
                    Send(Message.Hello, _nonce.Concat(_rules).ToArray());
                }
                if (!_verified && _proof != null && _session.PlayerCount == 2)
                {
                    var rival = _session.Players.Single(p => p.Id != _session.CurrentPlayer.Id);
                    if ((_rivalId != null && _rivalId != rival.Id) || !rival.Properties.TryGetValue("proof", out var proof) || proof.Value != Digest(_proof))
                        throw new InvalidDataException();
                    _rivalId = rival.Id;
                    _verified = true;
                    if (!_resuming) _transitionDeadline = Now + 15;
                    _lastPacket = Now;
                    Status = "Preparando partida";
                    if (!_host)
                    {
                        if (_resuming) Channel.AwaitRecovery();
                        Send(Message.Verified);
                    }
                    else if (_lockRoom == null)
                    {
                        var room = _session.AsHost();
                        room.IsLocked = true;
                        _lockRoom = room.SavePropertiesAsync();
                    }
                }
                if (!_verified)
                    return;
                if (_host && _clientVerified && _lockRoom.IsCompleted)
                {
                    if (!_lockRoom.IsCompletedSuccessfully) throw new InvalidDataException();
                    _clientVerified = false;
                    if (_resuming) _sendSnapshot = true;
                    else if (_generation == 0) Prepare();
                }
                if (_sendSnapshot)
                {
                    _sendSnapshot = false;
                    _awaitingRecovery = true;
                    _transitionDeadline = Now + 15;
                    if (++_recoveries > 2) throw new InvalidDataException();
                    Channel.AdvanceHost();
                    var replay = Channel.CaptureRecovery();
                    if (replay.Length > 180000) throw new InvalidDataException();
                    for (var i = 0; i < replay.Length; i += 900)
                        Send(Message.Chunk, new ArraySegment<byte>(replay, i, Math.Min(900, replay.Length - i)).ToArray());
                    Send(Message.End);
                }
                if (_restoring != null && _restoring.IsCompleted)
                {
                    if (!Channel.InstallRecovery(_restoring.GetAwaiter().GetResult()))
                        throw new InvalidDataException();
                    _restoring = null;
                    _resuming = false;
                    _transitionDeadline = double.PositiveInfinity;
                    Send(Message.Recovered);
                    if (Channel.Match.VersusResult.HasValue) Send(Message.ResultAck);
                }
                if (Now >= _heartbeat)
                {
                    _heartbeat = Now + 1;
                    Send(Message.Alive);
                }
                if (!CanPlay)
                {
                    if (_resuming || _awaitingRecovery || Channel?.NeedsRecovery == true)
                        Status = "Recuperando partida…";
                    else if (Channel != null && Now < _startAt)
                        Status = $"En {Math.Ceiling(_startAt - Now)}…";
                    return;
                }
                Status = Now - _lastPacket > 2 ? "Reconectando…" : _host ? "Online · Host" : "Online · Client";
                if (!_host || Channel.Match.VersusResult.HasValue)
                    return;
                var steps = _clock.TakeSteps(Now);
                for (var step = 0; step < steps; step++)
                    Channel.AdvanceHost();
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Online connection interrupted ({error.GetType().Name}).");
                Fail("Partida interrumpida");
            }
        }

        private void Send(Message kind, byte[] payload = null)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write((byte)kind);
            writer.Write(_generation);
            if (payload != null) writer.Write(payload);
            _connection.Send(stream.ToArray());
        }

        private void Prepare()
        {
            _preparedAt = Now;
            _transitionDeadline = Now + 15;
            _generation++;
            _seed = Guid.NewGuid().GetHashCode();
            Channel = null;
            Send(Message.Prepare, BitConverter.GetBytes(_seed));
        }

        private void Start(int delayMilliseconds)
        {
            Channel = new CompetitiveChannel(_config, _delivery, _seed, _generation, _host, _connection.Send);
            _startAt = Now + delayMilliseconds / 1000d;
            _clock = new HostTickClock(_startAt);
            _transitionDeadline = double.PositiveInfinity;
            _resultAcknowledged = false;
            _retries = 0;
            Status = "En 3 segundos";
            _recoveries = 0;
            _localVote = _remoteVote = false;
        }

        private void Receive(byte[] bytes)
        {
            if (_session == null || bytes.Length < 5 || Interrupted)
                return;
            if (bytes[0] == CompetitiveChannel.Version)
            {
                if (!_verified || Channel == null || Channel.NeedsRecovery || _awaitingRecovery || _resuming)
                    return;
                if (Channel.Receive(bytes, Now >= _startAt)) _lastPacket = Now;
                if (Channel.NeedsRecovery)
                {
                    _transitionDeadline = Now + 15;
                    Send(Message.Recover);
                }
                else if (!_host && Channel.Match.VersusResult.HasValue)
                    Send(Message.ResultAck);
                return;
            }
            var kind = (Message)bytes[0];
            var generation = BitConverter.ToInt32(bytes, 1);
            if (kind != Message.Hello && kind != Message.Prepare && kind != Message.Start && kind != Message.Chunk && bytes.Length != 5)
                return;
            if (kind == Message.Hello && !_verified && bytes.Length == 53 && generation == _generation)
            {
                if (!bytes.Skip(21).SequenceEqual(_rules))
                    throw new InvalidDataException();
                _proof = bytes.Skip(5).Take(16).ToArray();
                return;
            }
            if (kind == Message.Verified && _host && generation == _generation && bytes.Length == 5)
            {
                _clientVerified = true;
                return;
            }
            if (!_verified)
                return;
            if (kind == Message.Prepare && !_host && generation == _generation + 1 && bytes.Length == 9 &&
                (Channel == null || (_localVote && Channel.Match.VersusResult.HasValue)))
            {
                _transitionDeadline = Now + 15;
                _generation = generation;
                _seed = BitConverter.ToInt32(bytes, 5);
                Channel = null;
                Send(Message.Ready);
                return;
            }
            if (generation != _generation)
                return;
            switch (kind)
            {
                case Message.Alive:
                    _lastPacket = Now;
                    break;
                case Message.Ready when _host && Channel == null && _generation > 0:
                    var offset = Math.Min(1000, (int)((Now - _preparedAt) * 500));
                    Send(Message.Start, BitConverter.GetBytes(3000 - offset));
                    Start(3000);
                    break;
                case Message.Start when !_host && Channel == null && _generation > 0 && bytes.Length == 9:
                    var delay = BitConverter.ToInt32(bytes, 5);
                    if (delay is < 2000 or > 3000) throw new InvalidDataException();
                    Start(delay);
                    break;
                case Message.Leave:
                    Fail(Channel == null ? "Rival desconectado" : Channel.Match.VersusResult.HasValue ? "Rival salió de la sala" : "Victoria por abandono");
                    break;
                case Message.Vote when Channel?.Match.VersusResult != null:
                    _remoteVote = true;
                    if (_host && _localVote && _resultAcknowledged) Prepare();
                    break;
                case Message.ResultAck when _host && Channel?.Match.VersusResult != null:
                    _resultAcknowledged = true;
                    if (_localVote && _remoteVote) Prepare();
                    break;
                case Message.Recover when _host && Channel != null && !_awaitingRecovery:
                    _sendSnapshot = true;
                    break;
                case Message.Recovered when _host && _awaitingRecovery:
                    _resuming = _awaitingRecovery = false;
                    _transitionDeadline = double.PositiveInfinity;
                    _clock.Resume(Now);
                    break;
                case Message.Chunk when !_host && Channel?.NeedsRecovery == true:
                    _recovery ??= new MemoryStream();
                    if (bytes.Length is <= 5 or > 905 || _recovery.Length + bytes.Length - 5 > 180000) throw new InvalidDataException();
                    _recovery.Write(bytes, 5, bytes.Length - 5);
                    break;
                case Message.End when !_host && Channel?.NeedsRecovery == true:
                    if (_recovery == null || _restoring != null) throw new InvalidDataException();
                    var payload = _recovery.ToArray();
                    _recovery.Dispose();
                    _recovery = null;
                    var channel = Channel;
                    _restoring = Task.Run(() => channel.DecodeRecovery(payload), _lifetime.Token);
                    break;
            }
        }

        public void RequestRematch()
        {
            if (_localVote || Channel?.Match.VersusResult == null)
                return;
            _transitionDeadline = Now + 60;
            _localVote = true;
            Send(Message.Vote);
            if (_host && _remoteVote && _resultAcknowledged) Prepare();
        }

        private void Fail(string reason)
        {
            Interrupted = true;
            Status = reason;
        }

        public Task CloseAsync() => _closing ??= ReleaseAsync();

        private async Task ReleaseAsync()
        {
            _lifetime.Cancel();
            try
            {
                if (_opening != null) await _opening;
                if (_lockRoom != null) await _lockRoom;
                if (_connection.Connected)
                {
                    Send(Message.Leave);
                    _connection.Pump(_ => { });
                    _connection.Pump(_ => { });
                }
            }
            catch (Exception error) { Debug.LogWarning($"Relay close failed ({error.GetType().Name})."); }
            finally
            {
                _connection.Dispose();
                _recovery?.Dispose();
                _lifetime.Dispose();
            }
            if (_session == null) return;
            try
            {
                if (_session.IsHost && _host)
                    await _session.AsHost().DeleteAsync();
                else
                    await _session.LeaveAsync();
            }
            catch (Exception error) { Debug.LogWarning($"Session leave failed ({error.GetType().Name})."); }
        }
    }
}
