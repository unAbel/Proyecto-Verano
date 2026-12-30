using NUnit.Framework;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;

namespace ChainFall.Tests.EditMode
{
    public sealed class PuzzleSessionTests
    {
        private const int ClearTicks = 8;
        private const int SwapTicks = 4;
        private const int HoverTicks = 3;
        private const int FallTicks = 2;
        private const int PopInterval = 2;
        private const int TripleClear = ClearTicks + 3 * PopInterval;
        private const int TripleRelease = SwapTicks + TripleClear;
        private const int OneCellFall = HoverTicks + FallTicks;

        [Test]
        public void HorizontalSwapWithoutMatchRemainsInPlace()
        {
            var session = Create("CA....");
            var original = session.GetBoardSnapshot();

            Assert.That(Swap(session, 0, 1, 0), Is.True);
            Assert.That(KindAt(session, 0, 0), Is.EqualTo(PanelKind.Amber));
            Assert.That(session.Score, Is.Zero);
            Assert.That(original.GetPanel(0, 0).Kind, Is.EqualTo(PanelKind.Coral));
        }

        [Test]
        public void InvalidSwapsLeaveTheBoardUntouched()
        {
            var session = Create("CA....", "M.....");
            var before = session.GetBoardSnapshot();

            Assert.That(session.TrySwap(new BoardPosition(0, 0), new BoardPosition(0, 1)), Is.False);
            Assert.That(session.TrySwap(new BoardPosition(0, 0), new BoardPosition(1, 1)), Is.False);
            Assert.That(Swap(session, 0, -1, 0), Is.False);
            Assert.That(Swap(session, 0, 1, -1), Is.False);
            Assert.That(Swap(session, 2, 3, 0), Is.False);
            Assert.That(session.GetBoardSnapshot(), Is.SameAs(before));
        }

        [Test]
        public void SwapIntoEmptySpaceFallsAndPreservesColumnOrder()
        {
            var session = Create("CZ....", "A.....", "M.....");

            Assert.That(Swap(session, 0, 1, 1), Is.True);
            Assert.That(session.ReadPanel(1, 1).Phase, Is.EqualTo(PanelPhase.Swapping));
            Advance(session, SwapTicks + HoverTicks);
            Assert.That(session.ReadPanel(0, 1).IsFalling, Is.True);
            Advance(session, FallTicks);

            Assert.That(KindAt(session, 0, 0), Is.EqualTo(PanelKind.Coral));
            Assert.That(KindAt(session, 0, 1), Is.EqualTo(PanelKind.Mint));
            Assert.That(KindAt(session, 1, 1), Is.EqualTo(PanelKind.Amber));
            Assert.That(KindAt(session, 0, 2), Is.EqualTo(PanelKind.Empty));
        }

        [Test]
        public void UnsupportedPanelFallsIntoAnEmptyNeighborColumn()
        {
            var session = Create("C.....", "A.....");

            Assert.That(Swap(session, 0, 1, 1), Is.True);
            Advance(session, SwapTicks + HoverTicks);
            Assert.That(session.GetBoardSnapshot().GetPanel(1, 0).IsFalling, Is.True);
            Advance(session, FallTicks);
            Assert.That(KindAt(session, 1, 0), Is.EqualTo(PanelKind.Amber));
        }

        [Test]
        public void HorizontalMatchIsCommittedOnceAndLocksOnlyItsCells()
        {
            var session = Create("CCACMZ");
            Assert.That(Swap(session, 2, 3, 0), Is.True);
            Assert.That(Swap(session, 2, 3, 0), Is.False);
            Assert.That(Swap(session, 4, 5, 0), Is.True);
            Advance(session, SwapTicks);
            Assert.That(session.GetBoardSnapshot().GetPanel(1, 0).IsClearing, Is.True);

            Advance(session, TripleClear - 1);
            Assert.That(session.Score, Is.Zero);
            Advance(session, 1);
            Assert.That(session.Score, Is.EqualTo(30));
            Advance(session, ClearTicks);
            Assert.That(session.Score, Is.EqualTo(30));
        }

        [Test]
        public void VerticalMatchDoesNotTreatDiagonalsAsLines()
        {
            var session = Create("CA....", "CA....", "AC....");
            Assert.That(Swap(session, 0, 1, 2), Is.True);
            Advance(session, SwapTicks + ClearTicks + 6 * PopInterval);
            Assert.That(session.LastClear.Value.PanelCount, Is.EqualTo(6));

            var diagonal = Create("CAMZ..", "VCAM..", "ZVC...");
            Swap(diagonal, 2, 3, 0);
            Advance(diagonal, ClearTicks);
            Assert.That(diagonal.Score, Is.Zero);
        }

        [Test]
        public void CrossCountsEachOfItsFivePanelsOnce()
        {
            var session = Create("AMCZ..", "CCAC..", "AZCM..");
            Assert.That(Swap(session, 2, 3, 1), Is.True);
            Advance(session, SwapTicks + ClearTicks + 5 * PopInterval);
            Assert.That(session.LastClear.Value.PanelCount, Is.EqualTo(5));
            Assert.That(session.Score, Is.EqualTo(90));
        }

        [Test]
        public void ComboOfFourGrantsStopTimeAndKeepsInputAvailable()
        {
            var session = Create("CZ....", "CV....", "AC....", "CM....");
            Swap(session, 0, 1, 2);
            Advance(session, SwapTicks + ClearTicks + 4 * PopInterval);
            Assert.That(session.Score, Is.EqualTo(60));
            Assert.That(session.LastClear.Value.ChainDepth, Is.EqualTo(1));
            Assert.That(session.StopSecondsRemaining, Is.EqualTo(0.45).Within(0.001));
            Assert.That(session.CanRaise, Is.True);
            var stoppedRise = session.RiseFraction;
            Assert.That(Swap(session, 1, 2, 0), Is.True);
            for (var tick = 0; tick < 60 && session.StopSecondsRemaining > 0; tick++)
            {
                Advance(session, 1);
                Assert.That(session.RiseFraction, Is.EqualTo(stoppedRise));
            }
            Assert.That(session.StopSecondsRemaining, Is.Zero);
            Advance(session, 1);
            Assert.That(session.RiseFraction, Is.GreaterThan(stoppedRise));
        }

        [TestCase(0)]
        [TestCase(ClearTicks)]
        public void StableSwapDuringResolutionPreparesAnActiveChainOfThree(int preparationTick)
        {
            var session = Create("CCACMZ", "ZMM...", ".ZZ...");
            Swap(session, 2, 3, 0);
            preparationTick = System.Math.Max(SwapTicks, preparationTick);
            Advance(session, preparationTick);

            Assert.That(Swap(session, 3, 4, 0), Is.True);
            Advance(session, TripleRelease + OneCellFall + TripleClear - preparationTick);
            Assert.That(session.LastClear.Value.ChainDepth, Is.EqualTo(2));
            Assert.That(session.Score, Is.EqualTo(110));
            Advance(session, OneCellFall + TripleClear);
            Assert.That(session.LastClear.Value.ChainDepth, Is.EqualTo(3));
            Assert.That(session.Score, Is.EqualTo(240));
        }

        [Test]
        public void FallsOnlyBlockTheirSweptCellsIncludingEmptySource()
        {
            var session = Create("CCACMZ", "ZMMZA.");
            Swap(session, 2, 3, 0);
            Advance(session, TripleRelease + HoverTicks);

            Assert.That(session.GetBoardSnapshot().GetPanel(2, 0).IsFalling, Is.True);
            Assert.That(KindAt(session, 2, 1), Is.EqualTo(PanelKind.Empty));
            Assert.That(Swap(session, 3, 2, 1), Is.False);
            Assert.That(Swap(session, 4, 5, 1), Is.True);
            Advance(session, FallTicks);
            Assert.That(Swap(session, 3, 2, 1), Is.True);
        }

        [Test]
        public void EmptySwapDuringClearCanPrepareAnActiveChain()
        {
            var session = Create("CM.M..", "CA....", "AC....", "M.....");
            Assert.That(Swap(session, 0, 1, 2), Is.True);
            Advance(session, SwapTicks);
            Assert.That(session.GetBoardSnapshot().GetPanel(0, 0).IsClearing, Is.True);
            Assert.That(Swap(session, 3, 2, 0), Is.True);
            Assert.That(KindAt(session, 2, 0), Is.EqualTo(PanelKind.Mint));
            Advance(session, TripleClear + HoverTicks + 3 * FallTicks + TripleClear);
            Assert.That(session.LastClear.Value.ChainDepth, Is.EqualTo(2));
        }

        [Test]
        public void OverlappingIndependentClearsDoNotCountAsAChain()
        {
            var session = Create("CCACZZ", "VVAVMZ");
            Swap(session, 2, 3, 0);
            Advance(session, 1);
            Assert.That(Swap(session, 2, 3, 1), Is.True);
            Advance(session, TripleRelease);
            Assert.That(session.Score, Is.EqualTo(60));
            Assert.That(session.LastClear.Value.ChainDepth, Is.EqualTo(1));
            Assert.That(session.StopSecondsRemaining, Is.Zero);
        }

        [Test]
        public void AnUnpreparedFallDoesNotAwardChainOrLeaveStickyProvenance()
        {
            var session = Create("CCACMZ", "ZMM...");
            Swap(session, 2, 3, 0);
            Advance(session, TripleRelease + OneCellFall);

            Assert.That(Swap(session, 3, 4, 0), Is.True);
            Advance(session, TripleRelease);
            Assert.That(session.LastClear.Value.ChainDepth, Is.EqualTo(1));
            Assert.That(session.Score, Is.EqualTo(60));
        }

        [TestCase(1)]
        [TestCase(271)]
        [TestCase(-17)]
        public void SeedReproducesInitialBoardAndFirstMove(int seed)
        {
            var config = Config();
            var first = new PuzzleSession(config, seed);
            var second = new PuzzleSession(config, seed);
            for (var column = 0; column < PuzzleConfig.ColumnCount; column++)
            for (var row = 0; row < PuzzleConfig.RowCount; row++)
            {
                Assert.That(KindAt(first, column, row), Is.EqualTo(KindAt(second, column, row)));
                Assert.That(KindAt(first, column, row) == PanelKind.Empty, Is.EqualTo(row >= config.InitialRows));
            }
            Advance(first, 60);
            Advance(second, 60);
            Assert.That(first.Score, Is.Zero);
            Assert.That(Swap(first, 2, 3, 0), Is.True);
            Assert.That(Swap(second, 2, 3, 0), Is.True);
            Advance(first, SwapTicks);
            Advance(second, SwapTicks);
            var firstPanel = first.ReadPanel(0, 0);
            Assert.That(firstPanel.IsClearing, Is.True);
            Assert.That(second.ReadPanel(0, 0).ReleaseTick, Is.EqualTo(firstPanel.ReleaseTick));
            var remaining = (int)(firstPanel.ReleaseTick - first.Tick);
            Advance(first, remaining);
            Advance(second, remaining);
            Assert.That(first.Score, Is.GreaterThan(0));
            Assert.That(first.Score, Is.EqualTo(second.Score));
        }

        [Test]
        public void NaturalRisePromotesPreviewAndKeepsThePreviousBottom()
        {
            var session = Create("CAMZV.");
            var before = session.GetBoardSnapshot();
            Assert.That(before.GetPreview(0), Is.Not.EqualTo(PanelKind.Empty));
            Advance(session, 299);
            Assert.That(session.RiseFraction, Is.GreaterThan(0.99));
            Advance(session, 2);

            var after = session.GetBoardSnapshot();
            Assert.That(after.InsertedRows, Is.EqualTo(1));
            Assert.That(session.RiseFraction, Is.LessThan(0.02));
            for (var column = 0; column < PuzzleConfig.ColumnCount; column++)
            {
                Assert.That(after.GetPanel(column, 0).Kind, Is.EqualTo(before.GetPreview(column)));
                Assert.That(after.GetPanel(column, 1).Id, Is.EqualTo(before.GetPanel(column, 0).Id));
            }
        }

        [Test]
        public void ManualRaiseCompletesExactlyOneRowAndResetsFraction()
        {
            var session = Create("CA....");
            Advance(session, 15);
            Assert.That(session.RiseFraction, Is.GreaterThan(0));
            Assert.That(session.TryRaise(), Is.True);
            Assert.That(session.GetBoardSnapshot().InsertedRows, Is.Zero);
            Advance(session, 8);
            Assert.That(session.GetBoardSnapshot().InsertedRows, Is.EqualTo(1));
            Assert.That(session.RiseFraction, Is.Zero);
        }

        [Test]
        public void DifficultyIncreasesAtTheConfiguredIntervalAndCaps()
        {
            var session = new PuzzleSession(Config(riseStepSeconds: 1, maxRiseRowsPerSecond: 0.26), 7);
            Advance(session, 60);
            Assert.That(session.RiseSpeedRowsPerSecond, Is.EqualTo(0.24).Within(0.0001));
            Advance(session, 60);
            Assert.That(session.RiseSpeedRowsPerSecond, Is.EqualTo(0.26).Within(0.0001));
        }

        [Test]
        public void PauseAndLargeDeltaDoNotFastForwardTheRun()
        {
            var controller = new PuzzleSessionController(Config(), 1);
            controller.AdvanceFrame(60);
            Assert.That(controller.Session.Tick, Is.EqualTo(6));

            controller.Pause();
            controller.AdvanceFrame(60);
            Assert.That(Swap(controller.Session, 0, 1, 0), Is.False);
            Assert.That(controller.Session.TryRaise(), Is.False);
            Assert.That(controller.Session.Tick, Is.EqualTo(6));

            controller.Resume();
            controller.AdvanceFrame(1.0 / 60);
            Assert.That(controller.Session.Tick, Is.EqualTo(7));
        }

        [Test]
        public void TopGracePreventsOverflowAndEndsExactlyOnce()
        {
            var session = FullColumnSession();
            Assert.That(session.IsInDanger, Is.True);
            Assert.That(session.TryRaise(), Is.False);
            var top = session.GetBoardSnapshot().GetPanel(0, 11);
            Advance(session, session.Config.GraceTicks - 1);
            Assert.That(session.Result, Is.Null);
            Advance(session, 1);
            Assert.That(session.Status, Is.EqualTo(PuzzleStatus.GameOver));
            Assert.That(session.Result.Value.RunId, Is.EqualTo(session.RunId));
            Advance(session, 10);
            Assert.That(session.Tick, Is.EqualTo(session.Config.GraceTicks));
            Assert.That(session.GetBoardSnapshot().GetPanel(0, 11).Id, Is.EqualTo(top.Id));
            Assert.That(Swap(session, 0, 1, 11), Is.False);
        }

        [Test]
        public void SwappingTopPanelIntoAnEmptyColumnRescuesTheRun()
        {
            var session = FullColumnSession();
            Advance(session, session.Config.GraceTicks - 1);
            Assert.That(Swap(session, 0, 1, 11), Is.True);
            Advance(session, SwapTicks + HoverTicks + 11 * FallTicks);
            Assert.That(session.IsInDanger, Is.False);
            Assert.That(session.Result, Is.Null);
            Assert.That(KindAt(session, 1, 0), Is.EqualTo(PanelKind.Amber));
        }

        [Test]
        public void ConfirmedClearAndStopTimeFreezeGrace()
        {
            var session = Create("CCZ...", "ACV...", "MAC...", "ZCM...", "V.....", "A.....",
                "M.....", "Z.....", "V.....", "C.....", "A.....", "M.....");
            // Bring four Corals together without changing the occupied roof.
            var before = session.DangerSecondsRemaining;
            Assert.That(Swap(session, 1, 2, 2), Is.True);
            Advance(session, SwapTicks + ClearTicks + 4 * PopInterval);
            Assert.That(session.LastClear.Value.PanelCount, Is.EqualTo(4));
            Assert.That(session.DangerSecondsRemaining, Is.EqualTo(before - (SwapTicks - 1) / 60.0).Within(.001));
            Assert.That(session.StopSecondsRemaining, Is.EqualTo(0.80).Within(0.001));
        }

        [Test]
        public void RestartCreatesFreshClockBoardAndRun()
        {
            var controller = new PuzzleSessionController(Config(), 1);
            var first = controller.Session;
            Swap(first, 2, 3, 0);
            Advance(first, TripleRelease);
            controller.Pause();

            controller.Restart(1);

            Assert.That(controller.Session.RunId, Is.Not.EqualTo(first.RunId));
            Assert.That(controller.Session.GetBoardSnapshot(), Is.Not.SameAs(first.GetBoardSnapshot()));
            Assert.That(controller.Session.Status, Is.EqualTo(PuzzleStatus.Playing));
            Assert.That(controller.Session.Score, Is.Zero);
            Assert.That(controller.Session.Tick, Is.Zero);
            Assert.That(controller.Session.LastClear, Is.Null);
            Assert.That(controller.TryTakeResult(out _), Is.False);
        }

        private static PuzzleSession FullColumnSession() => Create(
            "C.....", "A.....", "M.....", "Z.....", "V.....", "C.....",
            "A.....", "M.....", "Z.....", "V.....", "C.....", "A.....");

        private static bool Swap(PuzzleSession session, int fromColumn, int toColumn, int row) =>
            session.TrySwap(new BoardPosition(fromColumn, row), new BoardPosition(toColumn, row));

        private static PanelKind KindAt(PuzzleSession session, int column, int row) =>
            session.GetBoardSnapshot().GetPanel(column, row).Kind;

        private static void Advance(PuzzleSession session, int tickCount)
        {
            for (var tick = 0; tick < tickCount; tick++)
                session.AdvanceOneTick();
        }

        private static PuzzleSession Create(params string[] rows)
        {
            var panels = new PanelKind[PuzzleConfig.ColumnCount, PuzzleConfig.RowCount];
            for (var row = 0; row < rows.Length; row++)
            for (var column = 0; column < PuzzleConfig.ColumnCount; column++)
            {
                panels[column, row] = rows[row][column] switch
                {
                    'C' => PanelKind.Coral,
                    'A' => PanelKind.Amber,
                    'M' => PanelKind.Mint,
                    'Z' => PanelKind.Azure,
                    'V' => PanelKind.Violet,
                    _ => PanelKind.Empty
                };
            }
            return new PuzzleSession(Config(), 42, new BoardState(panels));
        }

        private static PuzzleConfig Config(double riseStepSeconds = 30, double maxRiseRowsPerSecond = 0.70) =>
            new(5, ClearTicks, FallTicks, 0.20, 0.04, riseStepSeconds, maxRiseRowsPerSecond,
                2.0, 0.45, 0.10, 0.65, 0.15, 0.35, 1.50, 10, 20, 50,
                SwapTicks, HoverTicks, HoverTicks, PopInterval);
    }
}
