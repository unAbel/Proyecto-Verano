using System;
using System.Collections.Generic;
using ChainFall.Features.Puzzle.Domain;

namespace ChainFall.Features.Puzzle.Application
{
    public sealed class PuzzleSessionController
    {
        private const int MaxTicksPerFrame = 6;
        private const double TickDurationSeconds = 1.0 / PuzzleConfig.TicksPerSecond;
        private readonly Func<int, MatchAuthority> _create;
        private double _accumulatedSeconds;
        private MatchAuthority _authority;
        private bool _hasDeliveredResult;

        public PuzzleSessionController(PuzzleConfig config, int seed)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            _create = nextSeed => MatchAuthority.CreateSurvival(config, nextSeed);
            Restart(seed);
        }

        public PuzzleSessionController(PuzzleConfig config, ScenarioSetup scenario, GarbageDeliverySettings delivery,
            bool scheduleVolleys)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            var initial = scenario?.Copy();
            _create = _ => MatchAuthority.CreateSurvival(config, initial, delivery, scheduleVolleys);
            Restart(0);
        }

        internal PuzzleSession Session => _authority.SurvivalBoard;
        public IPuzzleReadView Board => _authority.ReadBoard(ParticipantSlot.First);
        public PuzzlePlayerInput PlayerInput { get; private set; }

        public void DrainEvents(List<PuzzleEvent> destination) => _authority.DrainEvents(ParticipantSlot.First, destination);
        public double SubTick => _accumulatedSeconds / TickDurationSeconds;

        public void AdvanceFrame(double deltaSeconds, Action afterTick = null)
        {
            if (Board.Status != PuzzleStatus.Playing || double.IsNaN(deltaSeconds) || deltaSeconds <= 0)
                return;

            _accumulatedSeconds += Math.Min(deltaSeconds, MaxTicksPerFrame * TickDurationSeconds);
            for (var frameTick = 0; frameTick < MaxTicksPerFrame && _accumulatedSeconds + 1e-10 >= TickDurationSeconds; frameTick++)
            {
                _accumulatedSeconds = Math.Max(0, _accumulatedSeconds - TickDurationSeconds);
                _authority.AdvanceOneTick();
                afterTick?.Invoke();
                if (Board.Status != PuzzleStatus.Playing)
                {
                    _accumulatedSeconds = 0;
                    break;
                }
            }
        }

        public void Pause() => _authority.PauseSurvival();

        public void Resume() => _authority.ResumeSurvival();

        public void Restart(int seed)
        {
            _authority = _create(seed);
            PlayerInput = new PuzzlePlayerInput(_authority, ParticipantSlot.First);
            _hasDeliveredResult = false;
            _accumulatedSeconds = 0;
        }

        public bool TryTakeResult(out RunResult result)
        {
            if (!_hasDeliveredResult && _authority.SurvivalResult is RunResult finished)
            {
                _hasDeliveredResult = true;
                result = finished;
                return true;
            }

            result = default;
            return false;
        }
    }
}
