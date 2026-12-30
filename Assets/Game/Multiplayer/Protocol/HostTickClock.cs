using System;
using ChainFall.Features.Puzzle.Domain;

namespace ChainFall.Multiplayer
{
    public sealed class HostTickClock
    {
        private const int MaxStepsPerFrame = 8;
        private const int MaxDebtTicks = 15 * PuzzleConfig.TicksPerSecond;
        private double _previousSeconds;
        private double _dueTicks;

        public HostTickClock(double startSeconds) => _previousSeconds = startSeconds;

        public void Resume(double nowSeconds) => _previousSeconds = nowSeconds;

        public int TakeSteps(double nowSeconds)
        {
            if (double.IsNaN(nowSeconds) || double.IsInfinity(nowSeconds))
                throw new ArgumentOutOfRangeException(nameof(nowSeconds));
            if (nowSeconds <= _previousSeconds) return 0;
            _dueTicks += (nowSeconds - _previousSeconds) * PuzzleConfig.TicksPerSecond;
            _previousSeconds = nowSeconds;
            if (_dueTicks > MaxDebtTicks)
                throw new TimeoutException("Host simulation exceeded its recovery window.");
            var steps = Math.Min(MaxStepsPerFrame, (int)_dueTicks);
            _dueTicks -= steps;
            return steps;
        }
    }
}
