using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Authoring;
using ChainFall.Features.Puzzle.Domain;
using ChainFall.Features.Puzzle.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ChainFall.Tests.EditMode
{
    public sealed class GameplayLabTests
    {
        private const string Authoring = "Assets/Game/Features/Puzzle/Authoring/";
        private const string Scenarios = Authoring + "Resources/GameplayScenarios/";

        [TestCase("BasicMatch", 2, 3, 0, 30, 0)]
        [TestCase("Combo4StopTime", 0, 1, 2, 60, 3)]
        [TestCase("Combo5Cross", 2, 3, 1, 90, 4)]
        [TestCase("SimultaneousMatches", 0, 1, 2, 120, 5)]
        [TestCase("Combo8", 0, 1, 2, 180, 7)]
        [TestCase("PassiveChain2", 2, 3, 0, 110, 6)]
        [TestCase("ShockPanels", 2, 3, 0, 30, 6)]
        public void AuthoredSwapProducesTheDocumentedScoreAndAttack(string scenario, int from, int to, int row,
            long score, int power)
        {
            var session = Draft(scenario).CreateController();
            Swap(session, from, to, row);
            Advance(session, 240);
            Assert.That(session.Board.Score, Is.EqualTo(score));
            var parts = Drain(session).Where(item => item.Kind == PuzzleEventKind.AttackConfirmed).ToArray();
            Assert.That(parts.Sum(item => item.Size.Area), Is.EqualTo(power));
            if (scenario == "ShockPanels")
                Assert.That(parts.Single().Size.Kind, Is.EqualTo(GarbageKind.Metal));
        }

        [TestCase("DirectGarbageContact", 1)]
        [TestCase("ClassicGarbagePropagation", 2)]
        [TestCase("MetalBoundary", 1)]
        [TestCase("MetalDirectContact", 1)]
        public void ConversionRespectsMaterialAndConfiguration(string scenario, int layers)
        {
            var session = Draft(scenario).CreateController();
            Swap(session, 2, 3, 0);
            Advance(session, 56);
            Assert.That(session.Board.ConvertedLayers, Is.EqualTo(layers));
            if (scenario == "MetalBoundary")
                Assert.That(session.Board.ReadGarbage(0).Size.Kind, Is.EqualTo(GarbageKind.Metal));
        }

        [Test]
        public void ChainedGarbageKeepsIdentityAndNeedsALaterClear()
        {
            var session = Draft("ChainedGarbage").CreateController();
            var id = session.Board.ReadGarbage(0).Id;
            Swap(session, 2, 3, 0);
            Advance(session, 42);
            Assert.That(session.Board.ReadGarbage(0).Id, Is.EqualTo(id));
            Assert.That(session.Board.ReadGarbage(0).Size.Kind, Is.EqualTo(GarbageKind.Normal));
            Assert.That(session.Board.ConvertedLayers, Is.Zero);
            Assert.That(Drain(session).Count(item => item.Kind == PuzzleEventKind.GarbageUnlocked), Is.EqualTo(1));
            Swap(session, 4, 5, 0);
            Advance(session, 4);
            Swap(session, 3, 4, 0);
            Advance(session, 58);
            Assert.That(session.Board.ConvertedLayers, Is.EqualTo(1));
        }

        [TestCase("SkillChain3", false)]
        [TestCase("UnlockAfterThreeBatches", true)]
        public void ActiveChainClearsThreeBatches(string scenario, bool locked)
        {
            var session = Draft(scenario).CreateController();
            if (locked)
                Assert.That(session.Board.ReadPanel(5, 0).LockedClearBatches, Is.EqualTo(3));
            Swap(session, 2, 3, 0);
            Advance(session, 4);
            Swap(session, 3, 4, 0);
            Advance(session, 220);
            Assert.That(session.Board.Score, Is.EqualTo(240));
            Assert.That(session.Board.BestChain, Is.EqualTo(3));
            var events = Drain(session);
            Assert.That(events.Count(item => item.Kind == PuzzleEventKind.PanelUnlocked), Is.EqualTo(locked ? 1 : 0));
            Assert.That(events.Any(item => item.Kind == PuzzleEventKind.AttackConfirmed &&
                item.Size.Width == 6 && item.Size.Height == 2), Is.True);
        }

        [TestCase("LockedPanelInMatch", 30)]
        [TestCase("LockedPanelNoMatch", 0)]
        public void LockedPanelCannotSwapAndMatchEligibilityIsConfigurable(string scenario, long score)
        {
            var session = Draft(scenario).CreateController();
            Assert.That(session.PlayerInput.TrySwap(new BoardPosition(0, 0), new BoardPosition(1, 0)), Is.False);
            Swap(session, 2, 3, 0);
            Advance(session, 45);
            Assert.That(session.Board.Score, Is.EqualTo(score));
        }

        [TestCase("CancellationPartial", 7, 3, 0)]
        [TestCase("CancellationFull", 3, 0, 0)]
        [TestCase("CancellationExcess", 3, 0, 4)]
        public void CancelledPowerIsRemovedFromPendingFIFOAndRemainderIsExplicit(string scenario, int cancelled,
            int pending, int excess)
        {
            var session = Draft(scenario).CreateController();
            Advance(session, 16);
            Swap(session, 0, 1, 2);
            Advance(session, 80);
            var events = Drain(session);
            Assert.That(events.Where(item => item.Kind == PuzzleEventKind.AttackCancelled)
                .Sum(item => item.Power), Is.EqualTo(cancelled));
            Assert.That(events.Where(item => item.Kind == PuzzleEventKind.AttackExcess)
                .Sum(item => item.Power), Is.EqualTo(excess));
            Assert.That(session.Board.PendingAttackPower, Is.EqualTo(pending));
            if (pending > 0)
                Assert.That(session.Board.ReadPendingAttack(0).Size.Kind, Is.EqualTo(GarbageKind.Metal));
        }

        [TestCase(GarbageKind.Normal)]
        [TestCase(GarbageKind.Metal)]
        [TestCase(GarbageKind.Chained)]
        public void TrimmingEveryRectangleConservesPowerAndMaterial(GarbageKind kind)
        {
            for (var width = 1; width <= 6; width++)
            for (var height = 1; height <= 12; height++)
            for (var power = 1; power <= width * height; power++)
            {
                var size = new GarbageSize(width, height, kind);
                AttackRules.SplitRemainder(size, power, out var primary, out var tail);
                Assert.That(primary.IsValid, Is.True);
                Assert.That(primary.Kind, Is.EqualTo(kind));
                Assert.That(primary.Area + tail.Area, Is.EqualTo(power));
                if (tail.IsValid)
                    Assert.That(tail.Kind, Is.EqualTo(kind));
            }
        }

        [Test]
        public void SmallRectsEnterAndKeepTypeOnLanding()
        {
            var session = Draft("SmallGarbage").CreateController();
            Advance(session, 220);
            var events = Drain(session);
            Assert.That(events.Where(item => item.Kind == PuzzleEventKind.GarbageImpact)
                .Select(item => (item.Size.Width, item.Size.Kind)),
                Is.EqualTo(new[] { (1, GarbageKind.Metal), (2, GarbageKind.Normal) }));
        }

        [Test]
        public void GarbageCounterattackUsesTheAuthoredSeed()
        {
            var session = Draft("GarbageCounterattack").CreateController();
            Swap(session, 2, 3, 0);
            Advance(session, 240);
            Assert.That(session.Board.BestChain, Is.EqualTo(2));
            Assert.That(session.Board.Score, Is.EqualTo(110));
            Assert.That(session.Board.ConvertedLayers, Is.EqualTo(2));
            Assert.That(Drain(session).Any(item => item.Kind == PuzzleEventKind.AttackConfirmed &&
                item.Source == AttackSource.Chain && item.Size.Area == 6), Is.True);
        }

        [Test]
        public void ChainedAttackIsGeneratedByARealChainAtTheConfiguredDepth()
        {
            var session = Draft("ChainedAttack").CreateController();
            Swap(session, 2, 3, 0);
            Advance(session, 4);
            Swap(session, 3, 4, 0);
            Advance(session, 99);
            Swap(session, 4, 5, 0);
            Advance(session, 4);
            Swap(session, 3, 4, 0);
            Advance(session, 230);
            Assert.That(session.Board.BestChain, Is.EqualTo(4));
            Assert.That(session.Board.Score, Is.EqualTo(420));
            Assert.That(Drain(session).Any(item => item.Kind == PuzzleEventKind.AttackConfirmed &&
                item.Size.Kind == GarbageKind.Chained && item.Size.Area == 18), Is.True);
        }

        [Test]
        public void LearningAndManualRaiseUseIndependentControls()
        {
            var normal = Draft("AutomaticRiseLearning").CreateController();
            Assert.That(normal.Board.RiseSpeedRowsPerSecond, Is.EqualTo(.10).Within(.00001));
            Advance(normal, 600);
            Assert.That(normal.Board.InsertedRows, Is.EqualTo(1));
            Advance(normal, 1500);
            Assert.That(normal.Board.RiseSpeedRowsPerSecond, Is.EqualTo(.15).Within(.00001));
            var manual = Draft("ManualRaise").CreateController();
            Advance(manual, 90);
            Assert.That(manual.Board.InsertedRows, Is.Zero);
            Assert.That(manual.PlayerInput.RequestRaise(), Is.True);
            Advance(manual, 8);
            Assert.That(manual.Board.InsertedRows, Is.EqualTo(1));
        }

        [Test]
        public void BoardEditorKeepsRectanglesAtomicAndRejectsOverlap()
        {
            var draft = Draft("BasicMatch");
            var editor = new ScenarioBoardEditor(draft.Scenario);
            Assert.That(editor.TryPaint(0, 2, BoardBrush.MetalGarbage, PanelKind.Coral, 2, 2, out _), Is.True);
            Assert.That(editor.TryPaint(1, 3, BoardBrush.Mint, PanelKind.Coral, 1, 1, out _), Is.False);
            Assert.That(editor.ReadCell(0, 2), Is.EqualTo("MT"));
            Assert.That(editor.TryPaint(1, 3, BoardBrush.Empty, PanelKind.Coral, 1, 1, out _), Is.True);
            Assert.That(draft.Scenario.Garbage, Is.Empty);
            Assert.That(editor.ReadCell(0, 2), Is.EqualTo("."));
        }

        [Test]
        public void LabStorePersistsOnlyValidatedDraftsAndRecoversBackup()
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                var store = new GameplayLabStore(path);
                var first = Draft("ShockPanels");
                Assert.That(store.TrySave(first, out var firstError), Is.True, firstError);
                var second = Draft("BasicMatch");
                Assert.That(store.TrySave(second, out var secondError), Is.True, secondError);
                second.Puzzle.InitialRiseRowsPerSecond = -4;
                Assert.That(store.TrySave(second, out _), Is.False);
                Assert.That(store.Load(out _).Scenario.BoardRows, Is.EqualTo(new[] { "CCACMZ" }));
                File.WriteAllText(Path.Combine(path, "gameplay-lab.json"), "bad");
                Assert.That(store.Load(out var warning).Scenario.BoardRows, Is.EqualTo(new[] { "SSASMV" }));
                Assert.That(warning, Does.Contain("gameplay-lab.json"));
                Assert.That(File.Exists(Path.Combine(path, "profile.json")), Is.False);
            }
            finally
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, true);
            }
        }

        [Test]
        public void EveryAuthoredScenarioBuildsAProductionAuthority()
        {
            var paths = AssetDatabase.FindAssets("t:GameplayScenarioConfigAsset", new[] { Scenarios.TrimEnd('/') });
            Assert.That(paths.Length, Is.GreaterThanOrEqualTo(26));
            foreach (var guid in paths)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var draft = Draft(Path.GetFileNameWithoutExtension(path));
                Assert.That(draft.CreateController().Board.Tick, Is.Zero, path);
            }
        }

        [Test]
        public void SimultaneousParticipantsCancelOnlyExistingQueuesBeforeTransferring()
        {
            var draft = Draft("Combo8");
            draft.Puzzle.Rules.EnableAttackCancellation = true;
            var config = draft.CreateConfig();
            var delivery = draft.Puzzle.CreateDelivery();
            var first = new PuzzleSession(config, 7, draft.Scenario.CreateBoard(config), delivery);
            var second = new PuzzleSession(config, 7, draft.Scenario.CreateBoard(config), delivery);
            first.EnqueueAttack(new GarbageSize(6, 1, GarbageKind.Chained), 0, 400);
            second.EnqueueAttack(new GarbageSize(5, 1, GarbageKind.Metal), 0, 400);
            var authority = new MatchAuthority(first, second);
            var command = PuzzleCommand.Swap(new BoardPosition(0, 2), new BoardPosition(1, 2));
            Assert.That(authority.TrySubmit(ParticipantSlot.Second, command), Is.True);
            Assert.That(authority.TrySubmit(ParticipantSlot.First, command), Is.True);
            for (var tick = 0; tick < 70; tick++)
                authority.AdvanceOneTick();
            Assert.That(first.PendingAttackPower, Is.EqualTo(2));
            Assert.That(second.PendingAttackPower, Is.EqualTo(1));
            Assert.That(first.ReadPendingAttack(0).Source, Is.EqualTo(AttackSource.Combo));
            Assert.That(second.ReadPendingAttack(0).Size.Width, Is.EqualTo(1));
            Assert.That(first.ReadPendingAttack(0).Origin, Is.EqualTo(IncomingAttackOrigin.Participant));
        }

        [Test]
        public void SchedulingWithTogglesKeepsTheScoreButChangesTheAttack()
        {
            var draft = Draft("Combo4StopTime");
            draft.Puzzle.Rules.EnableComboAttacks = false;
            draft.Puzzle.Rules.EnableStopTime = false;
            var controller = draft.CreateController();
            Swap(controller, 0, 1, 2);
            Advance(controller, 70);
            Assert.That(controller.Board.Score, Is.EqualTo(60));
            Assert.That(Drain(controller).Any(item => item.Kind is PuzzleEventKind.Stop or PuzzleEventKind.AttackConfirmed), Is.False);
        }

        [Test]
        public void InvalidBoardLeavesAnExistingControllerUntouched()
        {
            var draft = Draft("BasicMatch");
            var controller = draft.CreateController();
            Advance(controller, 13);
            draft.Scenario.Garbage = new[] { new ScenarioGarbage { Column = int.MaxValue, Row = 0, Width = 2, Height = 1 } };
            Assert.That(() => draft.CreateController(), Throws.ArgumentException);
            Assert.That(controller.Board.Tick, Is.EqualTo(13));
            Assert.That(controller.Board.ReadPanel(0, 0).Kind, Is.EqualTo(PanelKind.Coral));
        }

        [Test]
        public void DangerScenarioCanBeRescuedOrReachTopOutWithoutPlayerInput()
        {
            var draft = Draft("DangerTopOut");
            var lost = draft.CreateController();
            Advance(lost, 120);
            Assert.That(lost.Board.Status, Is.EqualTo(PuzzleStatus.GameOver));
            Assert.That(Drain(lost).Count(item => item.Kind == PuzzleEventKind.Defeat), Is.EqualTo(1));
            var rescued = draft.CreateController();
            Advance(rescued, 115);
            Swap(rescued, 0, 1, 11);
            Advance(rescued, 100);
            Assert.That(rescued.Board.Status, Is.EqualTo(PuzzleStatus.Playing));
            Assert.That(rescued.Board.IsInDanger, Is.False);
        }

        [Test]
        public void ConsecutivePressureWaitsDuringResolutionThenDeliversInOrder()
        {
            var session = Draft("ConsecutivePressure").CreateController();
            Advance(session, 35);
            Swap(session, 0, 1, 2);
            Advance(session, 17);
            Assert.That(session.Board.NextAttackWaitReason, Is.EqualTo(AttackWaitReason.Resolving));
            Advance(session, 200);
            var events = Drain(session);
            Assert.That(events.Where(item => item.Kind == PuzzleEventKind.GarbageEntered)
                .Select(item => item.Size.Kind), Is.EqualTo(new[] { GarbageKind.Normal, GarbageKind.Metal }));
        }

        [Test]
        public void PressureCanUseOnlyShockWithoutGrantingAComboOrChain()
        {
            var draft = Draft("BasicMatch");
            draft.Pressure.Mode = PressureMode.Automatic;
            draft.Pressure.FirstAttackSeconds = .25;
            draft.Pressure.AutomaticShockPercent = 100;
            draft.Puzzle.Rules.EnableComboAttacks = false;
            draft.Puzzle.Rules.EnableChainAttacks = false;
            var session = draft.CreateController();
            Advance(session, 15);
            var pending = session.Board.ReadPendingAttack(0);
            Assert.That(pending.Size.Kind, Is.EqualTo(GarbageKind.Metal));
            Assert.That(pending.Source, Is.EqualTo(AttackSource.Shock));
            Assert.That(pending.Origin, Is.EqualTo(IncomingAttackOrigin.SurvivalPressure));
            Assert.That(pending.PanelCount, Is.EqualTo(3));
            Assert.That(session.Board.Score, Is.Zero);
        }

        [TestCase(3, 40)]
        [TestCase(6, 10)]
        [TestCase(7, 0)]
        public void CounterattackDelayUsesOnlyPowerAfterCancellation(int pending, int delay)
        {
            var draft = Draft("Combo8");
            draft.Pressure.Mode = PressureMode.Automatic;
            draft.Puzzle.Rules.EnableAttackCancellation = true;
            var controller = draft.CreateController();
            controller.Session.EnqueueAttack(new GarbageSize(pending == 7 ? 6 : pending, 1, GarbageKind.Metal), 0, 500);
            if (pending == 7)
                controller.Session.EnqueueAttack(new GarbageSize(1, 1, GarbageKind.Chained), 1, 500);
            Swap(controller, 0, 1, 2);
            Advance(controller, 78);
            var signals = Drain(controller);
            Assert.That(signals.Where(item => item.Kind == PuzzleEventKind.RivalDelayed)
                .Sum(item => item.DurationTicks), Is.EqualTo(delay));
            Assert.That(controller.Session.NextPressureVolleyTick, Is.EqualTo(720 + delay));
        }

        [Test]
        public void ALockedPanelFallsAndRisesWithoutConvertingToFixedGeometry()
        {
            var draft = Draft("ManualRaise");
            draft.Scenario.BoardRows = new[] { "C.....", ".A...." };
            draft.Scenario.Locks = new[] { new ScenarioLock { Column = 1, Row = 1 } };
            var controller = draft.CreateController();
            var original = controller.Board.ReadPanel(1, 1);
            Advance(controller, 30);
            Assert.That(controller.Board.ReadPanel(1, 0).Id, Is.EqualTo(original.Id));
            Assert.That(controller.Board.ReadPanel(1, 0).LockedClearBatches, Is.EqualTo(3));
            Assert.That(controller.PlayerInput.RequestRaise(), Is.True);
            Advance(controller, 8);
            Assert.That(controller.Board.ReadPanel(1, 1).Id, Is.EqualTo(original.Id));
            Assert.That(controller.Board.ReadPanel(1, 1).LockedClearBatches, Is.EqualTo(3));
        }

        [Test]
        public void GameplayLabModalBuildsInsideSafeAreaAndAppliesThroughItsCallback()
        {
            var safeArea = new GameObject("TestSafeArea", typeof(RectTransform));
            try
            {
                var theme = AssetDatabase.LoadAssetAtPath<PuzzleTheme>(Authoring + "PuzzleTheme.asset");
                var draft = Draft("BasicMatch");
                var preset = AssetDatabase.LoadAssetAtPath<GameplayScenarioConfigAsset>(Scenarios + "BasicMatch.asset");
                PuzzleSessionController applied = null;
                var view = new GameplayLabView((RectTransform)safeArea.transform, theme, new[] { preset },
                    () => draft.Copy(), candidate => { applied = candidate.CreateController(); return null; },
                    () => { }, () => { }, () => { });
                view.Show(draft);
                Assert.That(view.IsOpen, Is.True);
                var modal = safeArea.transform.Find("GameplayLabModal");
                Assert.That(modal, Is.Not.Null);
                var buttons = modal.GetComponentsInChildren<Button>(true);
                var apply = buttons.Single(button => button.GetComponentInChildren<Text>().text == "Apply & Restart");
                apply.onClick.Invoke();
                Assert.That(applied.Board.Tick, Is.Zero);
                Assert.That(applied.Board.ReadPanel(0, 0).Kind, Is.EqualTo(PanelKind.Coral));
                view.Hide();
                Assert.That(view.IsOpen, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(safeArea);
            }
        }

        private static GameplayLabDraft Draft(string scenario)
        {
            var settings = AssetDatabase.LoadAssetAtPath<PuzzleConfigAsset>(Authoring + "EndlessPuzzleConfig.asset");
            var asset = AssetDatabase.LoadAssetAtPath<GameplayScenarioConfigAsset>(Scenarios + scenario + ".asset");
            Assert.That(settings, Is.Not.Null);
            Assert.That(asset, Is.Not.Null, scenario);
            var draft = settings.CreateDraft(7);
            asset.Populate(draft);
            return draft;
        }

        private static void Advance(PuzzleSessionController session, int ticks)
        {
            for (var index = 0; index < ticks; index++)
                session.AdvanceFrame(1.0 / PuzzleConfig.TicksPerSecond);
        }

        private static void Swap(PuzzleSessionController session, int from, int to, int row) =>
            Assert.That(session.PlayerInput.TrySwap(new BoardPosition(from, row), new BoardPosition(to, row)), Is.True,
                $"Swap {from}↔{to} at row {row}, tick {session.Board.Tick}");

        private static List<PuzzleEvent> Drain(PuzzleSessionController session)
        {
            var events = new List<PuzzleEvent>();
            session.DrainEvents(events);
            return events;
        }
    }
}
