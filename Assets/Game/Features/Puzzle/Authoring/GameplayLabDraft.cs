using System;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;
using UnityEngine;

namespace ChainFall.Features.Puzzle.Authoring
{
    [Serializable]
    public sealed class GameplayLabDraft
    {
        public const int CurrentVersion = 1;
        public int Version = CurrentVersion;
        public PuzzleTuning Puzzle;
        public PressureTuning Pressure;
        public ScenarioSetup Scenario;

        public PuzzleConfig CreateConfig()
        {
            ValidateSections();
            return Puzzle.CreateConfig(Pressure.CreateSettings(Puzzle.CreateDelivery()));
        }

        public PuzzleSessionController CreateController()
        {
            ValidateSections();
            var delivery = Puzzle.CreateDelivery();
            var pressure = Pressure.CreateSettings(delivery);
            return new PuzzleSessionController(Puzzle.CreateConfig(pressure), Scenario, delivery,
                Pressure.Mode == PressureMode.Scheduled);
        }

        public GameplayLabDraft Copy() => JsonUtility.FromJson<GameplayLabDraft>(JsonUtility.ToJson(this));

        private void ValidateSections()
        {
            if (Version != CurrentVersion || Puzzle == null || Pressure == null || Scenario == null)
                throw new ArgumentException("Gameplay Lab needs a supported version and Puzzle, Pressure and Scenario sections.");
        }
    }
}
