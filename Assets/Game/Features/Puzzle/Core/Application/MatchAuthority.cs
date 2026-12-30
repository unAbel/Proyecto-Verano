using System;
using System.Collections.Generic;
using ChainFall.Features.Puzzle.Domain;

namespace ChainFall.Features.Puzzle.Application
{
    public enum VersusOutcome { FirstWins, SecondWins, Draw }

    public sealed partial class MatchAuthority
    {
        private bool _isPrediction;
        private readonly PuzzleSession _first;
        private readonly PuzzleSession _second;
        private readonly int[] _acceptedSwaps = new int[2];
        private readonly bool[] _acceptedRaise = new bool[2];

        internal MatchAuthority(PuzzleSession first, PuzzleSession second = null)
        {
            _first = first ?? throw new ArgumentNullException(nameof(first));
            _second = second;
        }

        public MatchState CaptureState() => new(CloneState(true));

        internal MatchAuthority CloneState(bool includeReplay)
        {
            var copy = new MatchAuthority(_first.CopyWithoutEvents(), _second?.CopyWithoutEvents())
            {
                VersusResult = VersusResult,
                _firstSeed = _firstSeed,
                _secondSeed = _secondSeed,
                _competitiveDelivery = _competitiveDelivery,
                _isPrediction = _isPrediction || !includeReplay
            };
            _acceptedRaise.CopyTo(copy._acceptedRaise, 0);
            _acceptedSwaps.CopyTo(copy._acceptedSwaps, 0);
            if (includeReplay) copy._accepted.AddRange(_accepted);
            return copy;
        }

        public MatchAuthority CreatePrediction() => CloneState(false);

        public static MatchAuthority CreateSurvival(PuzzleConfig config, int seed) =>
            new(new PuzzleSession(config, seed));

        public static MatchAuthority CreateSurvival(PuzzleConfig config, ScenarioSetup scenario,
            GarbageDeliverySettings delivery, bool scheduleVolleys)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));
            if (scenario == null)
                throw new ArgumentNullException(nameof(scenario));
            if (delivery == null)
                throw new ArgumentNullException(nameof(delivery));
            return new MatchAuthority(new PuzzleSession(config, scenario.BoardSeed, null, scenario: scenario,
                survivalDelivery: delivery, scheduleScenarioVolleys: scheduleVolleys));
        }

        public static MatchAuthority CreateVersus(PuzzleConfig config, int firstSeed, int secondSeed,
            GarbageDeliverySettings delivery) =>
            CreateSeededVersus(config, firstSeed, secondSeed, delivery);

        private static MatchAuthority CreateSeededVersus(PuzzleConfig config, int firstSeed, int secondSeed,
            GarbageDeliverySettings delivery)
        {
            var match = CreateVersus(config, firstSeed, secondSeed, delivery, null, null);
            match._firstSeed = firstSeed;
            match._secondSeed = secondSeed;
            match._competitiveDelivery = delivery;
            return match;
        }

        internal static MatchAuthority CreateVersus(PuzzleConfig config, int firstSeed, int secondSeed,
            GarbageDeliverySettings delivery, BoardState firstBoard, BoardState secondBoard)
        {
            if (delivery == null)
                throw new ArgumentNullException(nameof(delivery));
            return new MatchAuthority(
                new PuzzleSession(config, firstSeed, firstBoard, delivery),
                new PuzzleSession(config, secondSeed, secondBoard, delivery));
        }

        public VersusOutcome? VersusResult { get; private set; }

        public IPuzzleReadView ReadBoard(ParticipantSlot participant) => BoardFor(participant) ??
            throw new ArgumentOutOfRangeException(nameof(participant));

        public bool TrySubmit(ParticipantSlot participant, PuzzleCommand command)
        {
            var board = BoardFor(participant);
            if (board == null || VersusResult.HasValue)
                return false;

            var index = (int)participant - 1;
            var swap = command.Action == PuzzleCommand.ActionKind.Swap;
            if (_second != null && (swap ? _acceptedSwaps[index] >= 3 : _acceptedRaise[index]))
                return false;
            var accepted = command.Action switch
            {
                PuzzleCommand.ActionKind.Swap => board.TrySwap(command.From, command.To),
                PuzzleCommand.ActionKind.Raise => board.TryRequestRaise(command.RaiseBufferTicks),
                _ => false
            };
            if (accepted && _second != null)
            {
                if (_competitiveDelivery != null && !_isPrediction)
                    _accepted.Add(((int)_first.Tick, participant, command));
                if (swap) _acceptedSwaps[index]++;
                else _acceptedRaise[index] = true;
            }
            return accepted;
        }

        public void AdvanceOneTick()
        {
            if (VersusResult.HasValue)
                return;

            _first.AdvanceOneTick();
            if (_second == null)
                return;

            _second.AdvanceOneTick();
            Array.Clear(_acceptedSwaps, 0, 2);
            Array.Clear(_acceptedRaise, 0, 2);
            var firstLost = _first.Status == PuzzleStatus.GameOver;
            var secondLost = _second.Status == PuzzleStatus.GameOver;
            if (firstLost || secondLost)
            {
                VersusResult = firstLost && secondLost ? VersusOutcome.Draw :
                    firstLost ? VersusOutcome.SecondWins : VersusOutcome.FirstWins;
                return;
            }

            // Neither board can receive an attack produced this tick until both have finished it.
            _first.DeliverOutgoingGarbageTo(_second);
            _second.DeliverOutgoingGarbageTo(_first);
        }

        public void DrainEvents(ParticipantSlot participant, List<PuzzleEvent> destination)
        {
            var board = BoardFor(participant) ?? throw new ArgumentOutOfRangeException(nameof(participant));
            board.DrainEvents(destination);
        }

        internal void PauseSurvival() => _first.Pause();
        internal void ResumeSurvival() => _first.Resume();
        internal PuzzleSession SurvivalBoard => _first;
        internal RunResult? SurvivalResult => _first.Result;

        private PuzzleSession BoardFor(ParticipantSlot participant) => participant switch
        {
            ParticipantSlot.First => _first,
            ParticipantSlot.Second => _second,
            _ => null
        };
    }

    public sealed class MatchState
    {
        private readonly MatchAuthority _snapshot;
        internal MatchState(MatchAuthority snapshot) => _snapshot = snapshot;
        public MatchAuthority Restore() => _snapshot.CloneState(true);
    }

    public sealed class PuzzlePlayerInput
    {
        private readonly Func<IPuzzleReadView> _read;


        private readonly Func<PuzzleCommand, bool> _submit;

        public PuzzlePlayerInput(MatchAuthority authority, ParticipantSlot participant, Func<PuzzleCommand, bool> submit = null,
            Func<IPuzzleReadView> read = null)
        {
            _read = read ?? (() => authority.ReadBoard(participant));
            _submit = submit ?? (command => authority.TrySubmit(participant, command));
        }

        public IPuzzleReadView Board => _read();

        public bool TrySwap(BoardPosition from, BoardPosition to) =>
            _submit(PuzzleCommand.Swap(from, to));

        public bool RequestRaise(int bufferTicks = 0) =>
            _submit(PuzzleCommand.Raise(bufferTicks));
    }
}
