using System;
using ChainFall.Features.Puzzle.Domain;
using UnityEngine;

namespace ChainFall.Features.Puzzle.Authoring
{
    [CreateAssetMenu(menuName = "ChainFall/Survival Pressure Config")]
    public sealed class SurvivalPressureConfigAsset : ScriptableObject
    {
        [SerializeField] private PressureTuning _tuning;

        public PressureTuning CreateTuning()
        {
            if (_tuning == null)
                throw new InvalidOperationException($"{name}: _tuning is required.");
            return JsonUtility.FromJson<PressureTuning>(JsonUtility.ToJson(_tuning));
        }
    }

    [Serializable]
    public sealed class PressureTuning
    {
        public double FirstAttackSeconds = 12;
        public double EarlyAttackIntervalSeconds = 12;
        public double MiddleAttackIntervalSeconds = 9;
        public double LateAttackIntervalSeconds = 7;
        public double MiddleStageSeconds = 40;
        public double LateStageSeconds = 80;
        public double MaxCounterDelaySeconds = 2;
        public int CounterTicksPerCell = 10;
        public int QueueAdmissionLimit = 12;
        public int FirstVolleyComboPanels = 4;
        public int EarlyComboMaximum = 5;
        public int MiddleComboMaximum = 7;
        public int LateComboMaximum = 9;
        public int MiddleChainPercent = 50;
        public int LateChainPercent = 75;
        public int MiddleChainDepth = 2;
        public int LateMaximumChainDepth = 4;
        public PressureMode Mode = PressureMode.Automatic;
        public bool UseIndependentPressureSeed;
        public int PressureSeed = 17;
        public bool EnableCounterattackDelay = true;
        public int AutomaticShockPercent;
        public int AutomaticShockPanelCount = 3;

        public SurvivalPressureSettings CreateSettings(GarbageDeliverySettings delivery)
        {
            if (Mode is not (PressureMode.Off or PressureMode.Automatic or PressureMode.Scheduled))
                throw new ArgumentOutOfRangeException(nameof(Mode), Mode, "Unknown pressure mode.");
            return Mode != PressureMode.Automatic ? null :
                new SurvivalPressureSettings(FirstAttackSeconds, EarlyAttackIntervalSeconds, MiddleAttackIntervalSeconds,
                    LateAttackIntervalSeconds, MiddleStageSeconds, LateStageSeconds, delivery, MaxCounterDelaySeconds,
                    CounterTicksPerCell, QueueAdmissionLimit, FirstVolleyComboPanels, EarlyComboMaximum, MiddleComboMaximum,
                    LateComboMaximum, MiddleChainPercent, LateChainPercent, MiddleChainDepth, LateMaximumChainDepth,
                    EnableCounterattackDelay, UseIndependentPressureSeed ? PressureSeed : null,
                    AutomaticShockPercent, AutomaticShockPanelCount);
        }
    }
}
