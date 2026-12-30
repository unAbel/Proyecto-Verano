using System;
using static ChainFall.Features.Puzzle.Domain.PuzzleConfig;

namespace ChainFall.Features.Puzzle.Domain
{
    public sealed class SurvivalPressureSettings
    {
        public SurvivalPressureSettings(double firstSeconds, double earlySeconds, double middleSeconds, double lateSeconds,
            double middleAtSeconds, double lateAtSeconds, GarbageDeliverySettings delivery, double counterDelayMaxSeconds,
            int counterTicksPerCell, int queueAdmissionLimit, int firstVolleyComboPanels, int earlyComboMaximum,
            int middleComboMaximum, int lateComboMaximum, int middleChainPercent, int lateChainPercent,
            int middleChainDepth, int lateMaximumChainDepth, bool enableCounterattackDelay = true, int? pressureSeed = null, int automaticShockPercent = 0, int automaticShockPanelCount = 3)
        {
            EnableCounterattackDelay = enableCounterattackDelay;
            PressureSeed = pressureSeed;
            if (automaticShockPercent is < 0 or > 100 || automaticShockPanelCount is < 3 or > ColumnCount * RowCount)
                throw new ArgumentException($"Invalid AutomaticShockPercent ({automaticShockPercent}) or AutomaticShockPanelCount ({automaticShockPanelCount}).");
            AutomaticShockPercent = automaticShockPercent;
            AutomaticShockPanelCount = automaticShockPanelCount;
            Delivery = delivery ?? throw new ArgumentNullException(nameof(delivery));
            FirstVolleyTick = RequirePositiveTimingTicks(firstSeconds, nameof(firstSeconds));
            EarlyIntervalTicks = RequirePositiveTimingTicks(earlySeconds, nameof(earlySeconds));
            MiddleIntervalTicks = RequirePositiveTimingTicks(middleSeconds, nameof(middleSeconds));
            LateIntervalTicks = RequirePositiveTimingTicks(lateSeconds, nameof(lateSeconds));
            MiddleStageTick = RequirePositiveTimingTicks(middleAtSeconds, nameof(middleAtSeconds));
            LateStageTick = RequirePositiveTimingTicks(lateAtSeconds, nameof(lateAtSeconds));
            CounterDelayMaxTicks = RequirePositiveTimingTicks(counterDelayMaxSeconds, nameof(counterDelayMaxSeconds));
            if (counterTicksPerCell < 0 || counterTicksPerCell > TicksPerSecond)
                throw new ArgumentOutOfRangeException(nameof(counterTicksPerCell));
            CounterTicksPerCell = counterTicksPerCell;
            const int boardCapacity = ColumnCount * RowCount;
            // Each pressure chain volley is a single rectangle no taller than the reserve.
            const int maxPressureChainDepth = RowCount + 1;
            if (queueAdmissionLimit < 1 || firstVolleyComboPanels is < AttackRules.MinimumComboPanels or > boardCapacity ||
                earlyComboMaximum < AttackRules.MinimumComboPanels || middleComboMaximum < earlyComboMaximum ||
                lateComboMaximum < middleComboMaximum || lateComboMaximum > boardCapacity ||
                middleChainPercent is < 0 or > 100 || lateChainPercent < middleChainPercent || lateChainPercent > 100 ||
                middleChainDepth < AttackRules.MinimumChainDepth || lateMaximumChainDepth < middleChainDepth ||
                lateMaximumChainDepth > maxPressureChainDepth)
                throw new ArgumentException("Survival pressure tuning is out of range.");

            QueueAdmissionLimit = queueAdmissionLimit;
            FirstVolleyComboPanels = firstVolleyComboPanels;
            EarlyComboMaximum = earlyComboMaximum;
            MiddleComboMaximum = middleComboMaximum;
            LateComboMaximum = lateComboMaximum;
            MiddleChainPercent = middleChainPercent;
            LateChainPercent = lateChainPercent;
            MiddleChainDepth = middleChainDepth;
            LateMaximumChainDepth = lateMaximumChainDepth;
            if (LateStageTick <= MiddleStageTick || EarlyIntervalTicks < MiddleIntervalTicks || MiddleIntervalTicks < LateIntervalTicks)
                throw new ArgumentException("Survival stages must increase in pressure.");
        }

        internal int QueueAdmissionLimit { get; }
        internal int FirstVolleyComboPanels { get; }
        internal int EarlyComboMaximum { get; }
        internal int MiddleComboMaximum { get; }
        internal int LateComboMaximum { get; }
        internal int MiddleChainPercent { get; }
        internal int LateChainPercent { get; }
        internal int MiddleChainDepth { get; }
        internal int LateMaximumChainDepth { get; }
        internal int FirstVolleyTick { get; }
        internal int EarlyIntervalTicks { get; }
        internal int MiddleIntervalTicks { get; }
        internal int LateIntervalTicks { get; }
        internal int MiddleStageTick { get; }
        internal int LateStageTick { get; }
        public GarbageDeliverySettings Delivery { get; }
        internal bool EnableCounterattackDelay { get; }
        internal int? PressureSeed { get; }
        internal int AutomaticShockPercent { get; }
        internal int AutomaticShockPanelCount { get; }
        internal int CounterDelayMaxTicks { get; }
        internal int CounterTicksPerCell { get; }

    }

    public sealed class GarbageDeliverySettings
    {
        public GarbageDeliverySettings(double warningSeconds, double firstWarningSeconds, double deliveryGapSeconds)
        {
            WarningTicks = RequirePositiveTimingTicks(warningSeconds, nameof(warningSeconds));
            FirstWarningTicks = RequirePositiveTimingTicks(firstWarningSeconds, nameof(firstWarningSeconds));
            GapTicks = deliveryGapSeconds == 0 ? 0 : RequirePositiveTimingTicks(deliveryGapSeconds, nameof(deliveryGapSeconds));
        }

        internal int WarningTicks { get; }
        internal int FirstWarningTicks { get; }
        internal int GapTicks { get; }
    }
}
