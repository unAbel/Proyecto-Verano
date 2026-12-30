using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;

namespace ChainFall.Multiplayer
{
    // Los mensajes llegan por un canal fiable y ordenado. Cada lote cierra [inicio, fin).
    public sealed class CompetitiveChannel
    {
        public const byte Version = 1;
        private const byte Input = 1;
        private const byte Commit = 2;
        private const int PredictionLimitTicks = 12;
        private readonly int _generation;
        private readonly int _seed;
        private readonly bool _host;
        private readonly Action<byte[]> _send;
        private readonly List<byte> _actions = new();
        private readonly Queue<(int Sequence, int Tick, PuzzleCommand Command)> _pending = new();
        private MatchAuthority _prediction;
        private double _predictionDebt;
        public IPuzzleReadView PresentedBoard => (_prediction ?? Match).ReadBoard(Local);
        private int _sequence;
        private int _acknowledged;
        private int _start;
        private int _requestsThisTick;
        private int _recoveries;
        private readonly PuzzleConfig _config;
        private readonly GarbageDeliverySettings _delivery;

        public MatchAuthority Match { get; private set; }
        public int ConfirmedTick { get; private set; }
        public bool NeedsRecovery { get; private set; }
        public ParticipantSlot Local => _host ? ParticipantSlot.First : ParticipantSlot.Second;
        public ParticipantSlot Remote => _host ? ParticipantSlot.Second : ParticipantSlot.First;

        public CompetitiveChannel(PuzzleConfig config, GarbageDeliverySettings delivery, int seed,
            int generation, bool host, Action<byte[]> send)
        {
            _config = config;
            _delivery = delivery;
            Match = MatchAuthority.CreateVersus(config, seed, seed, delivery);
            _generation = generation;
            _seed = seed;
            _host = host;
            _send = send ?? throw new ArgumentNullException(nameof(send));
        }

        private BinaryWriter Header(MemoryStream buffer, byte type)
        {
            var writer = new BinaryWriter(buffer);
            writer.Write(Version);
            writer.Write(type);
            writer.Write(_generation);
            return writer;
        }

        public bool Submit(PuzzleCommand command)
        {
            if (NeedsRecovery || Match.VersusResult.HasValue)
                return false;
            if (_host)
                return Accept(Local, command);
            if (_sequence - _acknowledged >= 16 || _requestsThisTick >= 4)
                return false;
            var encoded = command.Encode();
            _prediction ??= Match.CreatePrediction();
            if (!_prediction.TrySubmit(Local, command))
                return false;
            _pending.Enqueue((_sequence + 1, (int)PresentedBoard.Tick, command));
            using var buffer = new MemoryStream();
            using var writer = Header(buffer, Input);
            writer.Write(++_sequence);
            writer.Write(ConfirmedTick);
            writer.Write(encoded);
            _requestsThisTick++;
            _send(buffer.ToArray());
            return true;
        }

        public void AdvancePrediction(double seconds)
        {
            if (_host || NeedsRecovery || Match.VersusResult.HasValue || !(seconds > 0) || double.IsInfinity(seconds))
                return;
            _prediction ??= Match.CreatePrediction();
            _predictionDebt = Math.Min(PredictionLimitTicks, _predictionDebt + seconds * PuzzleConfig.TicksPerSecond);
            while (_predictionDebt >= 1 && PresentedBoard.Tick < ConfirmedTick + PredictionLimitTicks && !_prediction.VersusResult.HasValue)
            {
                _prediction.AdvanceOneTick();
                _predictionDebt--;
            }
        }

        private void Reconcile()
        {
            while (_pending.Count != 0 && _pending.Peek().Sequence <= _acknowledged)
                _pending.Dequeue();
            if ((_pending.Count == 0 && PresentedBoard.Tick <= ConfirmedTick) || Match.VersusResult.HasValue)
            {
                _prediction = null;
                _predictionDebt = 0;
                return;
            }
            var target = Math.Min(ConfirmedTick + PredictionLimitTicks, PresentedBoard.Tick);
            _prediction = Match.CreatePrediction();
            foreach (var item in _pending)
            {
                while (PresentedBoard.Tick < Math.Min(target, item.Tick) && !_prediction.VersusResult.HasValue)
                    _prediction.AdvanceOneTick();
                _prediction.TrySubmit(Local, item.Command);
            }
            while (PresentedBoard.Tick < target && !_prediction.VersusResult.HasValue)
                _prediction.AdvanceOneTick();
        }

        private bool Accept(ParticipantSlot slot, PuzzleCommand command)
        {
            if (!Match.TrySubmit(slot, command))
                return false;
            _actions.Add((byte)((ConfirmedTick - _start) * 2 + (int)slot - 1));
            _actions.Add(command.Encode());
            return true;
        }

        public void AdvanceHost()
        {
            if (!_host || Match.VersusResult.HasValue)
                return;
            Match.AdvanceOneTick();
            ConfirmedTick++;
            if (ConfirmedTick - _start < 6 && _actions.Count == 0 && !Match.VersusResult.HasValue &&
                ConfirmedTick % 60 != 0)
                return;
            using var buffer = new MemoryStream();
            using var writer = Header(buffer, Commit);
            writer.Write(_start);
            writer.Write(ConfirmedTick);
            writer.Write(_acknowledged);
            writer.Write((byte)_actions.Count);
            writer.Write(_actions.ToArray());
            if (ConfirmedTick % 60 == 0 || Match.VersusResult.HasValue)
                writer.Write(Match.CompetitiveHash(), 0, 16);
            _actions.Clear();
            _start = ConfirmedTick;
            _send(buffer.ToArray());
        }

        public bool Receive(byte[] packet, bool admitInput = true)
        {
            if (packet == null || packet.Length < 15 || packet.Length > 132 || NeedsRecovery)
                return false;
            using var reader = new BinaryReader(new MemoryStream(packet, false));
            if (reader.ReadByte() != Version || reader.ReadByte() != (_host ? Input : Commit) ||
                reader.ReadInt32() != _generation)
                return false;
            if (_host)
            {
                var sequence = reader.ReadInt32();
                var requested = reader.ReadInt32();
                if (packet.Length != 15 || sequence != _acknowledged + 1 ||
                    !PuzzleCommand.TryDecode(reader.ReadByte(), out var command))
                    return false;
                _acknowledged = sequence;
                return admitInput && requested >= 0 && requested >= ConfirmedTick - 120 && requested <= ConfirmedTick &&
                    Accept(Remote, command);
            }
            if (packet.Length < 19)
                return false;
            var start = reader.ReadInt32();
            var end = reader.ReadInt32();
            var ack = reader.ReadInt32();
            var length = reader.ReadByte();
            var trailing = packet.Length - 19 - length;
            if (start != ConfirmedTick || end <= start || end > start + 6 || ack < _acknowledged ||
                ack > _sequence || length % 2 != 0 || length > 16 * (end - start) ||
                trailing is not (0 or 16) || (end % 60 == 0 && trailing != 16))
                return false;
            var actions = reader.ReadBytes(length);
            for (var i = 0; i < length; i += 2)
                if (actions[i] / 2 >= end - start || (i > 0 && actions[i - 2] / 2 > actions[i] / 2) ||
                    !PuzzleCommand.TryDecode(actions[i + 1], out _))
                    return false;
            // Validar en aislamiento antes de publicar comandos, eventos y entradas de replay.
            var candidate = Match.CreatePrediction();
            if (!ApplyBatch(candidate, actions, start, end) ||
                (trailing == 16 && !candidate.CompetitiveHash().Take(16).SequenceEqual(reader.ReadBytes(16))) ||
                (candidate.VersusResult.HasValue && trailing != 16))
                return Diverged();
            ApplyBatch(Match, actions, start, end);
            ConfirmedTick = end;
            _acknowledged = ack;
            _requestsThisTick = 0;
            Reconcile();
            return true;
        }

        private static bool ApplyBatch(MatchAuthority target, byte[] actions, int start, int end)
        {
            var cursor = 0;
            for (var tick = start; tick < end; tick++)
            {
                if (target.VersusResult.HasValue)
                    return false;
                while (cursor < actions.Length && actions[cursor] / 2 == tick - start)
                {
                    var slot = (ParticipantSlot)(1 + actions[cursor++] % 2);
                    PuzzleCommand.TryDecode(actions[cursor++], out var command);
                    if (!target.TrySubmit(slot, command))
                        return false;
                }
                target.AdvanceOneTick();
            }
            return true;
        }

        private bool Diverged()
        {
            NeedsRecovery = true;
            return false;
        }

        public void AwaitRecovery()
        {
            if (!_host)
                NeedsRecovery = true;
        }

        // Al recuperar se cierra primero el tick que contiene solicitudes ya admitidas.
        public byte[] CaptureRecovery()
        {
            if (!_host)
                throw new InvalidOperationException("Only the host can provide state.");
            if (_actions.Count != 0)
                throw new InvalidOperationException("Finish the open tick before recovery.");
            _start = ConfirmedTick;
            _acknowledged = 0;
            return Match.CaptureReplay();
        }

        public bool Recover(byte[] replay) => InstallRecovery(DecodeRecovery(replay));

        public MatchAuthority DecodeRecovery(byte[] replay) =>
            MatchAuthority.TryRestoreReplay(replay, _config, _delivery, out var candidate) ? candidate : null;

        public bool InstallRecovery(MatchAuthority candidate)
        {
            if (_host || !NeedsRecovery || ++_recoveries > 2 || candidate == null ||
                !candidate.HasOpeningSeeds(_seed, _seed) || candidate.ReadBoard(Local).Tick < ConfirmedTick)
                return false;
            Match = candidate;
            ConfirmedTick = (int)candidate.ReadBoard(Local).Tick;
            _sequence = _acknowledged = _requestsThisTick = 0;
            _pending.Clear();
            _predictionDebt = 0;
            _prediction = null;
            Reconcile();
            NeedsRecovery = false;
            return true;
        }
    }
}
