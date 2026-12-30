using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using ChainFall.Features.Puzzle.Domain;

namespace ChainFall.Features.Puzzle.Application
{
    public sealed partial class MatchAuthority
    {
        public const int RulesVersion = 2;
        private const int ReplayVersion = 2;
        private const int MaxReplayTicks = 216000;
        private int _firstSeed;
        private int _secondSeed;
        private GarbageDeliverySettings _competitiveDelivery;
        private readonly List<(int Tick, ParticipantSlot Slot, PuzzleCommand Command)> _accepted = new();

        private static byte[] EncodeRules(PuzzleConfig config, GarbageDeliverySettings delivery)
        {
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer);
            writer.Write(RulesVersion);
            config.WriteCompetitionRules(writer, delivery);
            return buffer.ToArray();
        }

        public static byte[] RulesHash(PuzzleConfig config, GarbageDeliverySettings delivery)
        {
            using var hash = SHA256.Create();
            return hash.ComputeHash(EncodeRules(config, delivery));
        }

        public bool HasOpeningSeeds(int first, int second) =>
            _competitiveDelivery != null && _firstSeed == first && _secondSeed == second;

        public byte[] CompetitiveHash()
        {
            if (_competitiveDelivery == null)
                throw new InvalidOperationException("Expected a seeded competitive match.");
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer);
            writer.Write(RulesHash(_first.Config, _competitiveDelivery));
            writer.Write(VersusResult.HasValue ? (int)VersusResult.Value : -1);
            for (var i = 0; i < 2; i++)
            {
                writer.Write(_acceptedSwaps[i]);
                writer.Write(_acceptedRaise[i]);
            }
            _first.WriteCompetitiveState(writer);
            _second.WriteCompetitiveState(writer);
            using var hash = SHA256.Create();
            return hash.ComputeHash(buffer.ToArray());
        }

        // El estado inicial se reconstruye con las dos semillas y el contrato de reglas.
        public byte[] CaptureReplay()
        {
            if (_isPrediction || _competitiveDelivery == null)
                throw new InvalidOperationException("Replay requires a seeded competitive match.");
            if (_first.Tick > MaxReplayTicks)
                throw new InvalidOperationException("Replay exceeds one hour.");
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer);
            writer.Write(ReplayVersion);
            writer.Write(EncodeRules(_first.Config, _competitiveDelivery));
            writer.Write(_firstSeed);
            writer.Write(_secondSeed);
            writer.Write((int)_first.Tick);
            writer.Write(_accepted.Count);
            foreach (var entry in _accepted)
            {
                writer.Write(entry.Tick);
                writer.Write((byte)entry.Slot);
                writer.Write(entry.Command.Encode());
            }
            writer.Write(VersusResult.HasValue ? (int)VersusResult.Value : -1);
            writer.Write(CompetitiveHash());
            using var hash = SHA256.Create();
            writer.Write(hash.ComputeHash(buffer.ToArray()));
            return buffer.ToArray();
        }

        public static bool TryRestoreReplay(byte[] bytes, PuzzleConfig config, GarbageDeliverySettings delivery,
            out MatchAuthority restored)
        {
            restored = null;
            var encodedRules = EncodeRules(config, delivery);
            var fixedBytes = 88 + encodedRules.Length;
            if (bytes == null || bytes.Length < fixedBytes || bytes.Length > 4 * 1024 * 1024)
                return false;
            using var hash = SHA256.Create();
            if (!hash.ComputeHash(bytes, 0, bytes.Length - 32).SequenceEqual(bytes.Skip(bytes.Length - 32)))
                return false;
            using var reader = new BinaryReader(new MemoryStream(bytes, false));
            if (reader.ReadInt32() != ReplayVersion || !encodedRules.SequenceEqual(reader.ReadBytes(encodedRules.Length)))
                return false;
            var firstSeed = reader.ReadInt32();
            var secondSeed = reader.ReadInt32();
            var end = reader.ReadInt32();
            var count = reader.ReadInt32();
            if ((uint)end > MaxReplayTicks || (uint)count > 8 * (end + 1) || bytes.Length != fixedBytes + 6 * count)
                return false;
            var candidate = CreateVersus(config, firstSeed, secondSeed, delivery);
            var discarded = new List<PuzzleEvent>();
            bool AdvanceTo(int target)
            {
                if (target < candidate._first.Tick || target > end)
                    return false;
                while (candidate._first.Tick < target)
                {
                    if (candidate.VersusResult.HasValue)
                        return false;
                    candidate.AdvanceOneTick();
                    candidate._first.DrainEvents(discarded);
                    candidate._second.DrainEvents(discarded);
                }
                return true;
            }
            for (var i = 0; i < count; i++)
            {
                var tick = reader.ReadInt32();
                var slot = (ParticipantSlot)reader.ReadByte();
                if (!PuzzleCommand.TryDecode(reader.ReadByte(), out var command) ||
                    !AdvanceTo(tick) || !candidate.TrySubmit(slot, command))
                    return false;
            }
            if (!AdvanceTo(end) || reader.ReadInt32() != (candidate.VersusResult.HasValue ? (int)candidate.VersusResult.Value : -1)
                || !candidate.CompetitiveHash().SequenceEqual(reader.ReadBytes(32)))
                return false;
            candidate._first.DrainEvents(discarded);
            candidate._second.DrainEvents(discarded);
            restored = candidate;
            return true;
        }
    }
}
