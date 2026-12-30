using System;

namespace ChainFall.Features.Puzzle.Domain
{
    [Serializable]
    public sealed class PuzzleExperimentRules
    {
        public bool EnableComboAttacks = true;
        public bool EnableChainAttacks = true;
        public bool EnableGarbageConversion = true;
        public bool EnableClassicGarbagePropagation;
        public bool EnableAttackCancellation;
        public bool EnableStopTime = true;
        public bool EnableAutomaticRise = true;
        public bool EnableProgressiveRiseSpeed = true;
        public bool EnableManualRaise = true;
        public bool EnableShockPanels = true;
        public bool EnableMetalGarbage = true;
        public int ShockPanelPercent;
        public bool EnableChainedGarbage;
        public int ChainedGarbageMinimumChainDepth = 4;
        public int LockedPanelClearBatches = 3;
        public bool AllowLockedPanelsInMatches;
        public double HoverReductionIntervalSeconds = 22;

        internal PuzzleExperimentRules CopyValidated()
        {
            if (ShockPanelPercent is < 0 or > 100)
                throw new ArgumentOutOfRangeException(nameof(ShockPanelPercent), ShockPanelPercent, "Expected 0–100%.");
            if (ChainedGarbageMinimumChainDepth is < 4 or > 10)
                throw new ArgumentOutOfRangeException(nameof(ChainedGarbageMinimumChainDepth), ChainedGarbageMinimumChainDepth, "Expected depth 4–10.");
            if (LockedPanelClearBatches is < 1 or > 99)
                throw new ArgumentOutOfRangeException(nameof(LockedPanelClearBatches), LockedPanelClearBatches, "Expected 1–99 batches.");
            PuzzleConfig.RequirePositiveTimingTicks(HoverReductionIntervalSeconds, nameof(HoverReductionIntervalSeconds));
            return (PuzzleExperimentRules)MemberwiseClone();
        }
    }
}
