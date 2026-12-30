using System.IO;
using System;

namespace ChainFall.Features.Puzzle.Domain
{
    public sealed class PuzzleConfig
    {
        public const int ColumnCount = 6;
        public const int RowCount = 12;
        public const int StorageRows = RowCount * 2;
        public const int TicksPerSecond = 60;

        public PuzzleConfig(int initialRows, int clearTicks, int fallTicks, double riseRowsPerSecond,
            double riseStepRowsPerSecond, double riseStepSeconds, double maxRiseRowsPerSecond,
            double graceSeconds, double comboStopSeconds, double comboExtraSeconds,
            double chainStopSeconds, double chainExtraSeconds, double dangerStopSeconds,
            double maxStopSeconds, int panelPoints, int comboExtraPoints, int chainExtraPoints,
            int swapTicks = 4, int hoverTicks = 9, int minHoverTicks = 6, int popIntervalTicks = 4,
            int conversionTicks = 18, double raiseRowsPerSecond = 8, SurvivalPressureSettings pressure = null,
            int fastPopAfter = 12, double fastPopIntervalScale = .5, PuzzleExperimentRules rules = null, int? explicitFastPopIntervalTicks = null)
        {
            if (initialRows < 1 || initialRows >= RowCount)
                throw new ArgumentOutOfRangeException(nameof(initialRows));
            if (clearTicks < 1 || fallTicks < 1 || swapTicks < 1 || minHoverTicks < 1 ||
                hoverTicks < minHoverTicks || popIntervalTicks < 1 || conversionTicks < 1)
                throw new ArgumentException("Panel phase durations must be positive, with hover at least its minimum.");
            const int maximumPhaseTicks = TicksPerSecond * 60;
            if (clearTicks > maximumPhaseTicks || fallTicks > maximumPhaseTicks || swapTicks > maximumPhaseTicks ||
                hoverTicks > maximumPhaseTicks || popIntervalTicks > maximumPhaseTicks || conversionTicks > maximumPhaseTicks)
                throw new ArgumentException($"Panel phase durations cannot exceed {maximumPhaseTicks} ticks.");
            if (explicitFastPopIntervalTicks is int fast && (fast < 1 || fast > popIntervalTicks))
                throw new ArgumentOutOfRangeException(nameof(explicitFastPopIntervalTicks), fast,
                    "Expected from one tick up to PopIntervalTicks.");
            if (fastPopAfter < 1)
                throw new ArgumentOutOfRangeException(nameof(fastPopAfter));
            ValidateRange(fastPopIntervalScale, 0, 1, nameof(fastPopIntervalScale));
            ValidateRange(riseRowsPerSecond, 0.01, TicksPerSecond, nameof(riseRowsPerSecond));
            ValidateRange(riseStepRowsPerSecond, 0, TicksPerSecond, nameof(riseStepRowsPerSecond));
            ValidateRange(maxRiseRowsPerSecond, riseRowsPerSecond, TicksPerSecond, nameof(maxRiseRowsPerSecond));
            ValidateRange(riseStepSeconds, 1, 3600, nameof(riseStepSeconds));
            ValidateRange(graceSeconds, 0.1, 60, nameof(graceSeconds));
            ValidateRange(comboStopSeconds, 0, 60, nameof(comboStopSeconds));
            ValidateRange(comboExtraSeconds, 0, 60, nameof(comboExtraSeconds));
            ValidateRange(chainStopSeconds, 0, 60, nameof(chainStopSeconds));
            ValidateRange(chainExtraSeconds, 0, 60, nameof(chainExtraSeconds));
            ValidateRange(dangerStopSeconds, 0, 60, nameof(dangerStopSeconds));
            ValidateRange(maxStopSeconds, 0, 60, nameof(maxStopSeconds));
            if (panelPoints < 1 || comboExtraPoints < 0 || chainExtraPoints < 0)
                throw new ArgumentException("Panel points must be positive and bonuses nonnegative.");

            ValidateRange(raiseRowsPerSecond, 1, TicksPerSecond, nameof(raiseRowsPerSecond));
            Rules = (rules ?? new PuzzleExperimentRules()).CopyValidated();
            HoverReductionIntervalTicks = ToTicks(Rules.HoverReductionIntervalSeconds);
            SwapTicks = swapTicks;
            HoverTicks = hoverTicks;
            MinHoverTicks = minHoverTicks;
            PopIntervalTicks = popIntervalTicks;
            FastPopAfter = fastPopAfter;
            FastPopIntervalTicks = explicitFastPopIntervalTicks ?? Math.Max(1, (int)(popIntervalTicks * fastPopIntervalScale));
            ConversionTicks = conversionTicks;
            RaiseRowsPerSecond = raiseRowsPerSecond;
            Pressure = pressure;
            InitialRows = initialRows;
            ClearTicks = clearTicks;
            FallTicks = fallTicks;
            RiseRowsPerSecond = riseRowsPerSecond;
            RiseStepRowsPerSecond = riseStepRowsPerSecond;
            RiseStepTicks = ToTicks(riseStepSeconds);
            MaxRiseRowsPerSecond = maxRiseRowsPerSecond;
            GraceTicks = ToTicks(graceSeconds);
            ComboStopSeconds = comboStopSeconds;
            ComboExtraSeconds = comboExtraSeconds;
            ChainStopSeconds = chainStopSeconds;
            ChainExtraSeconds = chainExtraSeconds;
            DangerStopSeconds = dangerStopSeconds;
            MaxStopSeconds = maxStopSeconds;
            PanelPoints = panelPoints;
            ComboExtraPoints = comboExtraPoints;
            ChainExtraPoints = chainExtraPoints;
        }

        internal PuzzleExperimentRules Rules { get; }
        internal int HoverReductionIntervalTicks { get; }
        public int SwapTicks { get; }
        public int HoverTicks { get; }
        public int MinHoverTicks { get; }
        public int PopIntervalTicks { get; }
        private int FastPopAfter { get; }
        private int FastPopIntervalTicks { get; }
        public int ConversionTicks { get; }
        public double RaiseRowsPerSecond { get; }
        public SurvivalPressureSettings Pressure { get; }
        public int PopTick(int sequenceNumber) => ClearTicks
            + Math.Min(sequenceNumber, FastPopAfter) * PopIntervalTicks
            + Math.Max(0, sequenceNumber - FastPopAfter) * FastPopIntervalTicks;

        public int InitialRows { get; }
        public int ClearTicks { get; }
        public int FallTicks { get; }
        public double RiseRowsPerSecond { get; }
        public double RiseStepRowsPerSecond { get; }
        public int RiseStepTicks { get; }
        public double MaxRiseRowsPerSecond { get; }
        public int GraceTicks { get; }
        internal double ComboStopSeconds { get; }
        internal double ComboExtraSeconds { get; }
        internal double ChainStopSeconds { get; }
        internal double ChainExtraSeconds { get; }
        internal double DangerStopSeconds { get; }
        internal double MaxStopSeconds { get; }
        internal int PanelPoints { get; }
        internal int ComboExtraPoints { get; }
        internal int ChainExtraPoints { get; }

        private const long MicrosPerSecond = 1000000;
        private static long Micros(double seconds) => (long)Math.Round(seconds * MicrosPerSecond, MidpointRounding.AwayFromZero);

        internal int StopTicks(int count, int depth, bool nearTop)
        {
            var combo = count >= 4 ? Micros(ComboStopSeconds) + (count - 4) * Micros(ComboExtraSeconds) : 0;
            var chain = depth >= 2 ? Micros(ChainStopSeconds) + (depth - 2) * Micros(ChainExtraSeconds) : 0;
            var bonus = Math.Max(combo, chain) + (nearTop ? Micros(DangerStopSeconds) : 0);
            var duration = Math.Min(bonus, Micros(MaxStopSeconds));
            return (int)((duration * TicksPerSecond + MicrosPerSecond / 2) / MicrosPerSecond);
        }

        internal static int ToTicks(double seconds) => (int)Math.Round(seconds * TicksPerSecond, MidpointRounding.AwayFromZero);

        internal static int RequirePositiveTimingTicks(double seconds, string parameter)
        {
            ValidateRange(seconds, 1.0 / TicksPerSecond, 3600, parameter);
            return ToTicks(seconds);
        }

        private static void ValidateRange(double value, double min, double max, string parameter)
        {
            if (double.IsNaN(value) || value < min || value > max)
                throw new ArgumentOutOfRangeException(parameter, value, $"Expected a finite value between {min} and {max}.");
        }

        internal void WriteCompetitionRules(BinaryWriter writer, GarbageDeliverySettings delivery)
        {
            writer.Write(HoverReductionIntervalTicks);
            writer.Write(SwapTicks);
            writer.Write(HoverTicks);
            writer.Write(MinHoverTicks);
            writer.Write(PopIntervalTicks);
            writer.Write(FastPopAfter);
            writer.Write(FastPopIntervalTicks);
            writer.Write(ConversionTicks);
            writer.Write(RaiseRowsPerSecond);
            writer.Write(InitialRows);
            writer.Write(ClearTicks);
            writer.Write(FallTicks);
            writer.Write(RiseRowsPerSecond);
            writer.Write(RiseStepRowsPerSecond);
            writer.Write(RiseStepTicks);
            writer.Write(MaxRiseRowsPerSecond);
            writer.Write(GraceTicks);
            writer.Write(ComboStopSeconds);
            writer.Write(ComboExtraSeconds);
            writer.Write(ChainStopSeconds);
            writer.Write(ChainExtraSeconds);
            writer.Write(DangerStopSeconds);
            writer.Write(MaxStopSeconds);
            writer.Write(PanelPoints);
            writer.Write(ComboExtraPoints);
            writer.Write(ChainExtraPoints);
            writer.Write(Rules.EnableComboAttacks);
            writer.Write(Rules.EnableChainAttacks);
            writer.Write(Rules.EnableGarbageConversion);
            writer.Write(Rules.EnableClassicGarbagePropagation);
            writer.Write(Rules.EnableAttackCancellation);
            writer.Write(Rules.EnableStopTime);
            writer.Write(Rules.EnableAutomaticRise);
            writer.Write(Rules.EnableProgressiveRiseSpeed);
            writer.Write(Rules.EnableManualRaise);
            writer.Write(Rules.EnableShockPanels);
            writer.Write(Rules.EnableMetalGarbage);
            writer.Write(Rules.ShockPanelPercent);
            writer.Write(Rules.EnableChainedGarbage);
            writer.Write(Rules.ChainedGarbageMinimumChainDepth);
            writer.Write(Rules.LockedPanelClearBatches);
            writer.Write(Rules.AllowLockedPanelsInMatches);
            writer.Write(Rules.HoverReductionIntervalSeconds);
            writer.Write(delivery.WarningTicks);
            writer.Write(delivery.FirstWarningTicks);
            writer.Write(delivery.GapTicks);
        }
    }
}
