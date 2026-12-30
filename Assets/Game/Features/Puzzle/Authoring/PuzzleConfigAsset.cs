using System;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;
using UnityEngine;

namespace ChainFall.Features.Puzzle.Authoring
{
    [CreateAssetMenu(menuName = "ChainFall/Puzzle Config")]
    public sealed class PuzzleConfigAsset : ScriptableObject
    {
        [SerializeField] private PuzzleTuning _tuning;
        [SerializeField] private SurvivalPressureConfigAsset _pressure;

        [SerializeField] private AiSearchSettings _easy = AiSearchSettings.For(AiDifficulty.Easy);
        [SerializeField] private AiSearchSettings _normal = AiSearchSettings.For(AiDifficulty.Normal);
        [SerializeField] private AiSearchSettings _insane = AiSearchSettings.For(AiDifficulty.Insane);

        public AiSearchSettings AiSettings(AiDifficulty difficulty)
        {
            var settings = difficulty switch
            {
                AiDifficulty.Easy => _easy,
                AiDifficulty.Normal => _normal,
                AiDifficulty.Insane => _insane,
                _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
            };
            return settings?.ValidatedCopy() ?? throw new InvalidOperationException("Missing AI search settings.");
        }

        public GameplayLabDraft CreateDraft(int seed)
        {
            if (_tuning == null || !_pressure)
                throw new InvalidOperationException($"{name}: _tuning and _pressure are required.");
            return new GameplayLabDraft
            {
                Puzzle = JsonUtility.FromJson<PuzzleTuning>(JsonUtility.ToJson(_tuning)),
                Pressure = _pressure.CreateTuning(),
                Scenario = new ScenarioSetup { BoardSeed = seed }
            };
        }

        public PuzzleConfig CreateConfig() => CreateDraft(0).CreateConfig();
    }

    [Serializable]
    public sealed class PuzzleTuning
    {
        public int InitialRows = 5;
        public int SwapTicks = 4;
        public int ClearTicks = 22;
        public int PopIntervalTicks = 4;
        public int FastPopAfter = 12;
        public int HoverTicks = 9;
        public int MinimumHoverTicks = 6;
        public int FallTicks = 2;
        public int ConversionTicks = 18;
        public double InitialRiseRowsPerSecond = 0.10;
        public double RiseIncrementRowsPerSecond = 0.05;
        public double RiseIncreaseIntervalSeconds = 35;
        public double MaximumRiseRowsPerSecond = 0.9;
        public double ManualRaiseRowsPerSecond = 8;
        public double GraceSeconds = 2;
        public double ComboStopSeconds = 0.7;
        public double ComboExtraSeconds = 0.12;
        public double ChainStopSeconds = 0.95;
        public double ChainExtraSeconds = 0.2;
        public double DangerStopSeconds = 0.5;
        public double MaxStopSeconds = 2.75;
        public int PanelPoints = 10;
        public int ComboExtraPoints = 20;
        public int ChainExtraPoints = 50;
        public double AttackWarningSeconds = 1.45;
        public double FirstAttackWarningSeconds = 1.8;
        public double DeliveryGapSeconds = 0.8;
        public int FastPopIntervalTicks = 2;
        public PuzzleExperimentRules Rules = new();

        public GarbageDeliverySettings CreateDelivery() =>
            new(AttackWarningSeconds, FirstAttackWarningSeconds, DeliveryGapSeconds);

        public PuzzleConfig CreateConfig(SurvivalPressureSettings pressure)
        {
            if (Rules == null)
                throw new ArgumentException("Puzzle.Rules is required.");
            if (FastPopIntervalTicks < 1 || FastPopIntervalTicks > PopIntervalTicks)
                throw new ArgumentOutOfRangeException(nameof(FastPopIntervalTicks), FastPopIntervalTicks,
                    "Expected at least one tick and no more than PopIntervalTicks.");
            return new PuzzleConfig(InitialRows, ClearTicks, FallTicks, InitialRiseRowsPerSecond,
                RiseIncrementRowsPerSecond, RiseIncreaseIntervalSeconds, MaximumRiseRowsPerSecond,
                GraceSeconds, ComboStopSeconds, ComboExtraSeconds, ChainStopSeconds, ChainExtraSeconds,
                DangerStopSeconds, MaxStopSeconds, PanelPoints, ComboExtraPoints, ChainExtraPoints,
                SwapTicks, HoverTicks, MinimumHoverTicks, PopIntervalTicks, ConversionTicks, ManualRaiseRowsPerSecond,
                pressure, FastPopAfter, 1, Rules, FastPopIntervalTicks);
        }
    }
}
