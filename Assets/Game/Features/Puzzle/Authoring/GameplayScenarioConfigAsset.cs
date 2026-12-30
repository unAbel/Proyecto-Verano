using ChainFall.Features.Puzzle.Domain;
using UnityEngine;

namespace ChainFall.Features.Puzzle.Authoring
{
    [CreateAssetMenu(menuName = "ChainFall/Gameplay Scenario Config")]
    public sealed class GameplayScenarioConfigAsset : ScriptableObject
    {
        [SerializeField] private string _instructions;
        [SerializeField] private ScenarioSetup _setup;
        [SerializeField] private PuzzleConfigAsset _rulesPreset;
        [SerializeField] private PressureMode _pressureMode;
        [SerializeField] private bool _enableAutomaticRise;
        [SerializeField] private bool _enableCancellation;
        [SerializeField] private bool _enableClassicPropagation;
        [SerializeField] private bool _enableChainedGarbage;
        [SerializeField] private bool _allowLockedPanelsInMatches;
        [SerializeField] private int _lockedPanelClearBatches = 3;

#if UNITY_EDITOR
        internal ScenarioSetup SetupForAuthoring => _setup;
#endif
        public string Instructions => _instructions;

        public void Populate(GameplayLabDraft draft)
        {
            if (_setup == null || string.IsNullOrWhiteSpace(_instructions))
                throw new System.InvalidOperationException($"{name}: setup and instructions are required.");
            if (_rulesPreset)
            {
                var preset = _rulesPreset.CreateDraft(_setup.BoardSeed);
                draft.Puzzle = preset.Puzzle;
                draft.Pressure = preset.Pressure;
            }
            draft.Scenario = JsonUtility.FromJson<ScenarioSetup>(JsonUtility.ToJson(_setup));
            draft.Pressure.Mode = _pressureMode;
            draft.Puzzle.Rules.EnableAutomaticRise = _enableAutomaticRise;
            draft.Puzzle.Rules.EnableAttackCancellation = _enableCancellation;
            draft.Puzzle.Rules.EnableClassicGarbagePropagation = _enableClassicPropagation;
            draft.Puzzle.Rules.EnableChainedGarbage = _enableChainedGarbage;
            draft.Puzzle.Rules.AllowLockedPanelsInMatches = _allowLockedPanelsInMatches;
            draft.Puzzle.Rules.LockedPanelClearBatches = _lockedPanelClearBatches;
        }
    }
}
