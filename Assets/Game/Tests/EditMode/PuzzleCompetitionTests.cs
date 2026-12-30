using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;

namespace ChainFall.Tests.EditMode
{
    public sealed class PuzzleCompetitionTests
    {
        private const int SwapTicks = 4;
        private const int HoverTicks = 3;
        private const int FallTicks = 2;
        private const int ConversionTicks = 6;
        private const int TripleTicks = 14;

        [Test]
        public void ConcurrentSwapsRetainTheirOwnPanelIdsAndRejectOverlapUntilComplete()
        {
            var session = Start(Board("CAMZVA"));
            var first = session.ReadPanel(0, 0).Id;
            var second = session.ReadPanel(4, 0).Id;
            Assert.That(Swap(session, 0, 1), Is.True);
            Assert.That(Swap(session, 4, 5), Is.True);
            Assert.That(Swap(session, 1, 2), Is.False);
            Assert.That(session.ReadPanel(1, 0).From.ColumnIndex, Is.Zero);
            Assert.That(session.ReadPanel(5, 0).From.ColumnIndex, Is.EqualTo(4));
            Advance(session, SwapTicks - 1);
            Assert.That(Swap(session, 1, 2), Is.False);
            Advance(session, 1);
            Assert.That(Swap(session, 1, 2), Is.True);
            Assert.That(session.ReadPanel(2, 0).Id, Is.EqualTo(first));
            Assert.That(session.ReadPanel(5, 0).Id, Is.EqualTo(second));
            Assert.That(Events(session).Count(item => item.Kind == PuzzleEventKind.Swap), Is.EqualTo(3));
        }

        [Test]
        public void SuccessiveSwapsBetweenOccupiedAndEmptyKeepIdentityAndNeverRequireMatch()
        {
            var session = Start(Board("A....."));
            var id = session.ReadPanel(0, 0).Id;
            for (var column = 0; column < 5; column++)
            {
                Assert.That(Swap(session, column, column + 1), Is.True);
                Assert.That(session.ReadPanel(column + 1, 0).Id, Is.EqualTo(id));
                Assert.That(session.ReadPanel(column, 0).Phase, Is.EqualTo(PanelPhase.Swapping));
                Advance(session, SwapTicks);
            }
            Assert.That(Swap(session, 5, 6), Is.False);
            Assert.That(session.Score, Is.Zero);
        }

        [Test]
        public void SeparateLinesDetectedOnSameTickProduceOneComboAndAllPopEvents()
        {
            var session = Start(Board("CCACZZ", "VVAVMZ"));
            Assert.That(Swap(session, 2, 3), Is.True);
            Assert.That(Swap(session, 2, 3, 1), Is.True);
            Advance(session, SwapTicks);
            var start = Events(session);
            Assert.That(start.Count(item => item.Kind == PuzzleEventKind.ClearStarted), Is.EqualTo(6));
            Assert.That(start.Single(item => item.Kind == PuzzleEventKind.Combo).PanelCount, Is.EqualTo(6));
            Advance(session, 8 + 6 * 2);
            var end = Events(session);
            var pops = end.Where(item => item.Kind == PuzzleEventKind.Pop).ToArray();
            Assert.That(pops.Zip(pops.Skip(1), (first, second) => first.Tick < second.Tick).All(value => value), Is.True);
            Assert.That(pops.Length, Is.EqualTo(6));
            Assert.That(session.LastClear.Value.PanelCount, Is.EqualTo(6));
            Assert.That(session.LastClear.Value.ChainDepth, Is.EqualTo(1));
            Assert.That(session.Score, Is.EqualTo(120));
        }

        [Test]
        public void CanPrepareAnActiveChainWhileAPanelIsInPhysicalDescent()
        {
            var session = Start(Board("CCACMZ", "ZMM..."));
            Assert.That(Swap(session, 2, 3), Is.True);
            Advance(session, SwapTicks + TripleTicks + HoverTicks);
            Assert.That(session.ReadPanel(2, 0).Phase, Is.EqualTo(PanelPhase.Falling));
            Assert.That(Swap(session, 3, 4), Is.True);
            // Adjacent panels finish their swap after the landing. Use a separate
            // probe below to verify the short landing window with a longer descent.
            Advance(session, 32);
            Assert.That(session.LastClear.Value.ChainDepth, Is.EqualTo(1));

            session = Start(Board("CM.M..", "CA....", "AC....", "M....."));
            Assert.That(Swap(session, 0, 1, 2), Is.True);
            Advance(session, SwapTicks + TripleTicks + HoverTicks);
            Assert.That(session.ReadPanel(0, 2).Phase, Is.EqualTo(PanelPhase.Falling));
            Assert.That(Swap(session, 3, 2), Is.True);
            Advance(session, 3 * FallTicks + TripleTicks);
            Assert.That(session.LastClear.Value.ChainDepth, Is.EqualTo(2));
        }

        [Test]
        public void RectangularGarbageMovesAsAUnitAndStopsOnAnySupportingColumn()
        {
            var board = Board("..A...");
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 2), 1, 5, 0), Is.True);
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 1), 2, 6, 0), Is.False);
            var session = Start(board);
            var id = session.ReadGarbage(0).Id;
            Advance(session, 12);
            var block = session.ReadGarbage(0);
            Assert.That(block.Id, Is.EqualTo(id));
            Assert.That(block.Position.RowIndex, Is.EqualTo(1));
            Assert.That(block.Size.Height, Is.EqualTo(2));
            Assert.That(block.Phase, Is.EqualTo(GarbagePhase.Resting));
            Assert.That(Swap(session, 1, 2, 1), Is.False);
            Assert.That(Events(session).Count(item => item.Kind == PuzzleEventKind.GarbageImpact), Is.EqualTo(1));
        }

        [Test]
        public void SideBySideBlocksRequireTheirOwnContactAndKeepTheirIdentity()
        {
            var board = Board("CCACMZ");
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 2), 0, 1, 0), Is.True);
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 2), 3, 1, 0), Is.True);
            var session = Start(board);
            var touchedId = session.ReadGarbage(0).Id;
            var neighborId = session.ReadGarbage(1).Id;

            Assert.That(Swap(session, 2, 3), Is.True);
            Advance(session, SwapTicks);

            Assert.That(session.ReadGarbage(0).Phase, Is.EqualTo(GarbagePhase.Converting));
            Assert.That(session.ReadGarbage(1).Phase, Is.EqualTo(GarbagePhase.Resting));
            var started = Events(session).Single(item => item.Kind == PuzzleEventKind.GarbageConverting);
            Assert.That(started.EntityId, Is.EqualTo(touchedId));
            Assert.That(started.Size.Height, Is.EqualTo(1));

            Advance(session, TripleTicks + ConversionTicks);
            var touched = session.ReadGarbage(0);
            var neighbor = session.ReadGarbage(1);
            Assert.That(touched.Id, Is.EqualTo(touchedId));
            Assert.That(touched.Size.Height, Is.EqualTo(1));
            Assert.That(touched.Position.RowIndex, Is.EqualTo(2));
            Assert.That(neighbor.Id, Is.EqualTo(neighborId));
            Assert.That(neighbor.Size.Height, Is.EqualTo(2));
            Assert.That(neighbor.Position.RowIndex, Is.EqualTo(1));
            for (var column = 0; column < 3; column++)
            {
                Assert.That(session.ReadPanel(column, 1).Id, Is.GreaterThan(0));
                Assert.That(session.ReadPanel(column + 3, 1).IsGarbage, Is.True);
            }
            var completed = Events(session).Single(item => item.Kind == PuzzleEventKind.GarbageConverted);
            Assert.That(completed.EntityId, Is.EqualTo(touchedId));
            Assert.That(session.ConvertedLayers, Is.EqualTo(1));
        }

        [Test]
        public void StackedIndependentBlocksDoNotConvertThroughTheirSupport()
        {
            var board = Board("CCACMZ");
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 2), 0, 1, 0), Is.True);
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 1), 0, 3, 0), Is.True);
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 1), 0, 4, 0), Is.True);
            var session = Start(board);
            var ids = Enumerable.Range(0, 3).Select(index => session.ReadGarbage(index).Id).ToArray();

            Assert.That(Swap(session, 2, 3), Is.True);
            Advance(session, SwapTicks + TripleTicks + ConversionTicks);

            var events = Events(session);
            Assert.That(events.Single(item => item.Kind == PuzzleEventKind.GarbageConverting).EntityId, Is.EqualTo(ids[0]));
            Assert.That(events.Single(item => item.Kind == PuzzleEventKind.GarbageConverted).EntityId, Is.EqualTo(ids[0]));
            Assert.That(session.GarbageCount, Is.EqualTo(3));
            for (var index = 1; index < 3; index++)
            {
                var block = session.ReadGarbage(index);
                Assert.That(block.Id, Is.EqualTo(ids[index]));
                Assert.That(block.Position.RowIndex, Is.EqualTo(index + 2));
                Assert.That(block.Size.Height, Is.EqualTo(1));
                Assert.That(block.Phase, Is.EqualTo(GarbagePhase.Resting));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AlignedOrDiagonalWithoutAnEdgeDoesNotConvert(bool diagonal)
        {
            var board = diagonal
                ? Board("C.A...", "C.M...", "C.Z...")
                : Board("C.....", "C.....", "C.....");
            var column = diagonal ? 1 : 3;
            var row = diagonal ? 3 : 0;
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 1), column, row, 0), Is.True);
            var session = Start(board);
            var id = session.ReadGarbage(0).Id;

            Advance(session, 1 + TripleTicks + ConversionTicks);

            var events = Events(session);
            Assert.That(events.Count(item => item.Kind == PuzzleEventKind.Pop), Is.EqualTo(3));
            Assert.That(events.Any(item => item.Kind is PuzzleEventKind.GarbageConverting or PuzzleEventKind.GarbageConverted), Is.False);
            Assert.That(session.ConvertedLayers, Is.Zero);
            var block = session.ReadGarbage(0);
            Assert.That(block.Id, Is.EqualTo(id));
            Assert.That(block.Position.RowIndex, Is.EqualTo(row));
            Assert.That(block.Size.Height, Is.EqualTo(1));
            Assert.That(block.Phase, Is.EqualTo(GarbagePhase.Resting));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LateralContactAcrossSeveralCellsConvertsOnlyTheBottomLayer(bool matchOnRight)
        {
            var board = matchOnRight
                ? Board("...A..", "...C..", "...C..", "...C..")
                : Board("..A...", "..C...", "..C...", "..C...");
            var column = matchOnRight ? 0 : 3;
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 4), column, 0, 0), Is.True);
            var session = Start(board);
            var id = session.ReadGarbage(0).Id;

            Advance(session, 1 + TripleTicks + ConversionTicks);

            var block = session.ReadGarbage(0);
            Assert.That(block.Id, Is.EqualTo(id));
            Assert.That(block.Position.RowIndex, Is.EqualTo(1));
            Assert.That(block.Size.Height, Is.EqualTo(3));
            var events = Events(session);
            Assert.That(events.Single(item => item.Kind == PuzzleEventKind.GarbageConverting).EntityId, Is.EqualTo(id));
            var converted = events.Single(item => item.Kind == PuzzleEventKind.GarbageConverted);
            Assert.That(converted.EntityId, Is.EqualTo(id));
            Assert.That(converted.Position.RowIndex, Is.Zero);
            Assert.That(session.ConvertedLayers, Is.EqualTo(1));
        }

        [Test]
        public void MatchRestingOnGarbageCanConvertTheBottomLayer()
        {
            var board = Board("......", "CCC...");
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 1), 0, 0, 0), Is.True);
            var session = Start(board);
            var id = session.ReadGarbage(0).Id;

            Advance(session, 1 + TripleTicks + ConversionTicks);

            var converted = Events(session).Single(item => item.Kind == PuzzleEventKind.GarbageConverted);
            Assert.That(converted.EntityId, Is.EqualTo(id));
            Assert.That(converted.Position.RowIndex, Is.Zero);
            Assert.That(session.GarbageCount, Is.Zero);
        }

        [Test]
        public void SimultaneousMatchesCanConvertDifferentDirectlyTouchedBlocks()
        {
            var board = Board("CCCVVV");
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 2), 0, 1, 0), Is.True);
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 2), 3, 1, 0), Is.True);
            var session = Start(board);
            var ids = new[] { session.ReadGarbage(0).Id, session.ReadGarbage(1).Id };

            Advance(session, 1 + 8 + 6 * 2 + ConversionTicks);

            var events = Events(session);
            Assert.That(events.Single(item => item.Kind == PuzzleEventKind.Combo).PanelCount, Is.EqualTo(6));
            Assert.That(events.Where(item => item.Kind == PuzzleEventKind.GarbageConverting).Select(item => item.EntityId),
                Is.EquivalentTo(ids));
            Assert.That(events.Where(item => item.Kind == PuzzleEventKind.GarbageConverted).Select(item => item.EntityId),
                Is.EquivalentTo(ids));
            Assert.That(session.ConvertedLayers, Is.EqualTo(2));
            Assert.That(session.ReadGarbage(0).Size.Height, Is.EqualTo(1));
            Assert.That(session.ReadGarbage(1).Size.Height, Is.EqualTo(1));
        }

        [Test]
        public void ConvertedPanelsCanChainAndRemoveTheRemainingLayer()
        {
            var board = Board("CCACMZ");
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 2), 0, 1, 0), Is.True);
            var seed = Enumerable.Range(0, 5000).First(value =>
            {
                var generator = new PanelRowGenerator(value);
                generator.CreatePreview(board);
                var first = generator.ChooseConversion();
                return first == generator.ChooseConversion() && first == generator.ChooseConversion();
            });
            var session = Start(board, seed);
            var blockId = session.ReadGarbage(0).Id;
            Assert.That(Swap(session, 2, 3), Is.True);
            Advance(session, SwapTicks + TripleTicks + ConversionTicks + HoverTicks + FallTicks);
            Assert.That(session.ReadGarbage(0).Phase, Is.EqualTo(GarbagePhase.Converting));
            var events = Events(session);
            var starts = events.Where(item => item.Kind == PuzzleEventKind.GarbageConverting).ToArray();
            Assert.That(starts.Select(item => item.EntityId), Is.EqualTo(new[] { blockId, blockId }));
            Assert.That(starts[1].Tick, Is.GreaterThan(starts[0].Tick + TripleTicks + ConversionTicks));
            var chain = events.Single(item => item.Kind == PuzzleEventKind.Chain);
            Assert.That(chain.ChainDepth, Is.EqualTo(2));
            Advance(session, TripleTicks + ConversionTicks + HoverTicks + FallTicks + 25);
            Assert.That(session.GarbageCount, Is.Zero);
            Assert.That(Events(session).Any(item => item.Kind == PuzzleEventKind.AttackConfirmed && item.Size.Width == 6), Is.True);
        }

        [Test]
        public void PartialConversionWithNoFollowUpReleasesTheNextIncomingAttack()
        {
            var board = Board("CCACMZ");
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 2), 0, 1, 0), Is.True);
            var seed = Enumerable.Range(0, 5000).First(value =>
            {
                var generator = new PanelRowGenerator(value);
                generator.CreatePreview(board);
                var first = generator.ChooseConversion();
                var second = generator.ChooseConversion();
                var third = generator.ChooseConversion();
                return first != second && second != third && third != PanelKind.Amber;
            });
            var session = Start(board, seed);
            session.EnqueueAttack(new GarbageSize(3, 1), 3, 1);
            Assert.That(Swap(session, 2, 3), Is.True);
            Advance(session, SwapTicks + TripleTicks + ConversionTicks);
            Assert.That(session.ReadGarbage(0).Size.Height, Is.EqualTo(1));
            Assert.That(session.PendingAttackCount, Is.EqualTo(1));

            Advance(session, 50);
            var events = Events(session);
            Assert.That(events.Count(item => item.Kind == PuzzleEventKind.Chain), Is.Zero);
            Assert.That(events.Count(item => item.Kind == PuzzleEventKind.GarbageEntered), Is.EqualTo(1));
            Assert.That(session.PendingAttackCount, Is.Zero);
            Assert.That(session.GarbageCount, Is.EqualTo(2));
        }

        [Test]
        public void GarbageMakesARealTopOutAfterLandingAndGrace()
        {
            var board = Board("A.....", "M.....", "Z.....", "V.....", "C.....", "A.....",
                "M.....", "Z.....", "V.....", "C.....");
            var session = Start(board);
            session.EnqueueAttack(new GarbageSize(6, 2), 0, 1);
            Advance(session, 1);
            Assert.That(session.IsInDanger, Is.False);
            Advance(session, 12);
            Assert.That(session.ReadGarbage(0).Phase, Is.EqualTo(GarbagePhase.Resting));
            Assert.That(session.IsInDanger, Is.True);
            Assert.That(session.Result, Is.Null);
            Advance(session, session.Config.GraceTicks);
            Assert.That(session.Status, Is.EqualTo(PuzzleStatus.GameOver));
            Assert.That(Events(session).Count(item => item.Kind == PuzzleEventKind.Defeat), Is.EqualTo(1));
        }

        [Test]
        public void WarnedAttacksWaitDuringClearAndLandInFifoOrder()
        {
            var session = Start(Board("CCACMZ"));
            session.EnqueueAttack(new GarbageSize(3, 1), 0, 4);
            session.EnqueueAttack(new GarbageSize(5, 1), 1, 2);
            Assert.That(Swap(session, 2, 3), Is.True);
            Advance(session, SwapTicks + TripleTicks - 1);
            Assert.That(session.PendingAttackCount, Is.EqualTo(2));
            Assert.That(session.GarbageCount, Is.Zero);
            Advance(session, 65);
            var events = Events(session);
            Assert.That(events.Where(item => item.Kind == PuzzleEventKind.IncomingAttack).Select(item => item.Size.Width),
                Is.EqualTo(new[] { 3, 5 }));
            Assert.That(events.Where(item => item.Kind == PuzzleEventKind.GarbageEntered).Select(item => item.Size.Width),
                Is.EqualTo(new[] { 3, 5 }));
            Assert.That(events.Count(item => item.Kind == PuzzleEventKind.GarbageImpact), Is.EqualTo(2));
        }

        [Test]
        public void AttackTableKeepsSeparateShapesAndUsesFullWidthForChains()
        {
            var result = new List<GarbageSize>();
            AttackRules.AddCombo(3, result);
            AttackRules.AddCombo(8, result);
            AttackRules.AddCombo(11, result);
            AttackRules.AddChain(4, result);
            Assert.That(result.Select(piece => piece.Width), Is.EqualTo(new[] { 3, 4, 5, 6, 6 }));
            Assert.That(result.Select(piece => piece.Height), Is.EqualTo(new[] { 1, 1, 1, 1, 3 }));
        }

        [Test]
        public void SendingAComboDelaysTheNextSurvivalVolley()
        {
            var opponent = CreatePressureSettings(1, 14, 10, 7.5, 45, 90, 1.25, 2);
            var session = Start(Board("CZ....", "CV....", "AC....", "CM...."), opponent: opponent);
            Assert.That(session.NextPressureVolleyTick, Is.EqualTo(60));
            Assert.That(Swap(session, 0, 1, 2), Is.True);
            Advance(session, SwapTicks + 8 + 4 * 2);
            var sent = Events(session).Single(item => item.Kind == PuzzleEventKind.AttackConfirmed);
            Assert.That(sent.Size.Width, Is.EqualTo(3));
            Assert.That(session.NextPressureVolleyTick, Is.EqualTo(90));
            Advance(session, 69);
            Assert.That(session.PendingAttackCount, Is.Zero);
            Advance(session, 1);
            Assert.That(session.PendingAttackCount, Is.EqualTo(1));
            Assert.That(session.ReadPendingAttack(0).ReadyTick, Is.EqualTo(165));
        }

        [Test]
        public void SeededSurvivalPressureProgressesAndCapsCounterDelayPerVolley()
        {
            var config = CreatePressureSettings(1, 4, 3, 2, 6, 12, 1, 2);
            var first = new SurvivalPressure(config, 301);
            var second = new SurvivalPressure(config, 301);
            var counter = new List<GarbageSize> { new(6, 5) };
            first.DelayNextVolley(1, counter.Sum(size => size.Area));
            first.DelayNextVolley(2, counter.Sum(size => size.Area));
            second.DelayNextVolley(1, counter.Sum(size => size.Area));
            Assert.That(first.NextAttackTick, Is.EqualTo(180));
            var a = new List<GarbageSize>();
            var b = new List<GarbageSize>();
            foreach (var expected in new[] { 180, 420, 600, 780, 900 })
            {
                Assert.That(first.TryEmit(expected, a), Is.True);
                Assert.That(second.TryEmit(expected, b), Is.True);
                Assert.That(a.Select(s => (s.Width, s.Height)), Is.EqualTo(b.Select(s => (s.Width, s.Height))));
                a.Clear();
                b.Clear();
            }
            Assert.That(first.NextAttackTick, Is.EqualTo(1020));
        }

        [Test]
        public void PauseAndRestartFreezeAndDiscardCompetitiveState()
        {
            var opponent = CreatePressureSettings(.1, 14, 10, 7.5, 45, 90, 1.25, 2);
            var controller = new PuzzleSessionController(Config(opponent), 3);
            for (var i = 0; i < 6; i++)
                controller.AdvanceFrame(1.0 / 60);
            Assert.That(controller.Session.PendingAttackCount, Is.EqualTo(1));
            controller.Pause();
            controller.AdvanceFrame(1);
            Assert.That(controller.Session.PendingAttackCount, Is.EqualTo(1));
            Assert.That(controller.Session.Tick, Is.EqualTo(6));
            controller.Restart(3);
            Assert.That(controller.Session.Tick, Is.Zero);
            Assert.That(controller.Session.PendingAttackCount, Is.Zero);
            Assert.That(controller.Session.GarbageCount, Is.Zero);
            Assert.That(Events(controller.Session), Is.Empty);
        }

        [Test]
        public void RaiseSpendsStopTimeAndAdvancesANumberOfTicksBeforePromotion()
        {
            var session = Start(Board("CZ....", "CV....", "AC....", "CM...."));
            Assert.That(Swap(session, 0, 1, 2), Is.True);
            Advance(session, SwapTicks + 8 + 4 * 2);
            Assert.That(session.StopSecondsRemaining, Is.GreaterThan(0));
            Assert.That(session.TryRaise(), Is.True);
            Assert.That(session.StopSecondsRemaining, Is.Zero);
            Assert.That(session.InsertedRows, Is.Zero);
            Advance(session, 1);
            Assert.That(session.RiseFraction, Is.GreaterThan(.1));
            Advance(session, 7);
            Assert.That(session.InsertedRows, Is.EqualTo(1));
        }

        [Test]
        public void RepeatedHorizontalSwapsCannotFreezeTheStack()
        {
            var session = Start(Board("CAMZV."));
            for (var cycle = 0; cycle < 8; cycle++)
            {
                Assert.That(Swap(session, 0, 1), Is.True);
                Advance(session, SwapTicks);
            }
            Assert.That(session.Score, Is.Zero);
            Assert.That(session.RiseFraction, Is.EqualTo(32 * .20 / 60).Within(.00001));
        }

        [Test]
        public void RaisingARowDuringAnActiveSwapRemapsBothEndpoints()
        {
            var session = Start(Board("CAMZV."));
            Advance(session, 299);
            var first = session.ReadPanel(0, 0).Id;
            var second = session.ReadPanel(1, 0).Id;
            Assert.That(Swap(session, 0, 1), Is.True);
            Advance(session, 1);

            var moved = session.ReadPanel(1, 1);
            Assert.That(session.InsertedRows, Is.EqualTo(1));
            Assert.That(moved.Id, Is.EqualTo(first));
            Assert.That(moved.Phase, Is.EqualTo(PanelPhase.Swapping));
            Assert.That(moved.From.RowIndex, Is.EqualTo(1));
            Assert.That(moved.From.ColumnIndex, Is.EqualTo(0));
            Assert.That(session.ReadPanel(0, 1).Id, Is.EqualTo(second));
            Advance(session, SwapTicks - 1);
            Assert.That(session.ReadPanel(1, 1).Phase, Is.Not.EqualTo(PanelPhase.Swapping));
        }

        [Test]
        public void ReadyAttackDoesNotWaitForDisjointHorizontalSwaps()
        {
            var session = Start(Board("CAMZV.", "AC...."));
            session.EnqueueAttack(new GarbageSize(3, 1), 3, 2);
            Assert.That(Swap(session, 0, 1), Is.True);
            Advance(session, 1);
            Assert.That(Swap(session, 0, 1, 1), Is.True);
            Advance(session, 1);

            Assert.That(session.PendingAttackCount, Is.Zero);
            Assert.That(session.ReadPanel(1, 0).Phase, Is.EqualTo(PanelPhase.Swapping));
            Assert.That(session.ReadPanel(1, 1).Phase, Is.EqualTo(PanelPhase.Swapping));
            Assert.That(Events(session).Count(item => item.Kind == PuzzleEventKind.GarbageEntered), Is.EqualTo(1));
        }

        [Test]
        public void ReadyAttackWaitsForASwapInItsFootprint()
        {
            var session = Start(Board("CAMZV."));
            session.EnqueueAttack(new GarbageSize(3, 1), 2, 1);
            Assert.That(Swap(session, 2, 3), Is.True);
            Advance(session, 3);
            Assert.That(session.PendingAttackCount, Is.EqualTo(1));
            Advance(session, 1);
            Assert.That(session.PendingAttackCount, Is.Zero);
            Assert.That(Events(session).Single(item => item.Kind == PuzzleEventKind.GarbageEntered).Tick, Is.EqualTo(4));
        }

        [Test]
        public void StaggeredSwapsCannotKeepARivalAttackWaitingForever()
        {
            var session = Start(Board("CAMZV.", "..ZC.."));
            session.EnqueueAttack(new GarbageSize(3, 1), 2, 1);
            Assert.That(Swap(session, 2, 3), Is.True);
            Advance(session, 2);
            Assert.That(Swap(session, 2, 3, 1), Is.True);
            Advance(session, 2);
            Assert.That(session.PendingAttackCount, Is.EqualTo(1));
            Assert.That(Swap(session, 2, 3), Is.True);
            Advance(session, 1);

            Assert.That(session.PendingAttackCount, Is.Zero);
            Assert.That(Events(session).Single(item => item.Kind == PuzzleEventKind.GarbageEntered).Tick, Is.EqualTo(5));
        }

        [Test]
        public void IncomingPiecesAreSpacedAfterThePreviousDeliveryLands()
        {
            var opponent = CreatePressureSettings(60, 12, 9, 7, 40, 80, 1.45, 2, 1.8, .8);
            var session = Start(Board("CAMZV."), opponent: opponent);
            session.EnqueueAttack(new GarbageSize(3, 1), 0, 1);
            session.EnqueueAttack(new GarbageSize(3, 1), 3, 1);
            long landing = 0;
            for (var tick = 0; tick < 40 && landing == 0; tick++)
            {
                Advance(session, 1);
                landing = Events(session).Where(item => item.Kind == PuzzleEventKind.GarbageImpact)
                    .Select(item => item.Tick).FirstOrDefault();
            }
            Assert.That(landing, Is.GreaterThan(0));
            Advance(session, 47);
            Assert.That(session.PendingAttackCount, Is.EqualTo(1));
            Advance(session, 1);
            Assert.That(Events(session).Single(item => item.Kind == PuzzleEventKind.GarbageEntered).Tick,
                Is.EqualTo(landing + 48));
        }

        [Test]
        public void RevealedLayerMatchesTheActualConvertedPanels()
        {
            var board = Board("CCACMZ");
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 2), 0, 1, 0), Is.True);
            var session = Start(board);
            Assert.That(Swap(session, 2, 3), Is.True);
            Advance(session, SwapTicks);
            var snapshot = session.ReadGarbage(0);
            Assert.That(snapshot.RevealTick, Is.EqualTo(snapshot.EndTick - ConversionTicks));
            var colors = Enumerable.Range(0, 3).Select(snapshot.ReadRevealedPanel).ToArray();
            Assert.That(colors, Has.None.EqualTo(PanelKind.Empty));
            Advance(session, (int)(snapshot.EndTick - session.Tick));
            for (var column = 0; column < colors.Length; column++)
                Assert.That(session.ReadPanel(column, 1).Kind, Is.EqualTo(colors[column]));
            Assert.That(session.ConvertedLayers, Is.EqualTo(1));
        }

        [Test]
        public void ComboOfEightPublishesBothShapesAndTheActualCounterDelay()
        {
            var opponent = CreatePressureSettings(1, 14, 10, 7.5, 45, 90, 1.25, 2);
            var session = Start(Board("CA....", "CA....", "AC....", "CA...."), opponent: opponent);
            Assert.That(Swap(session, 0, 1, 2), Is.True);
            Advance(session, SwapTicks);
            var prepared = Events(session).Where(item => item.Kind == PuzzleEventKind.AttackPrepared).ToArray();
            Assert.That(prepared.Select(item => item.Size.Width), Is.EqualTo(new[] { 3, 4 }));
            Assert.That(prepared.All(item => item.Source == AttackSource.Combo && item.PanelCount == 8), Is.True);

            Advance(session, 8 + 8 * 2);
            var signals = Events(session);
            Assert.That(signals.Where(item => item.Kind == PuzzleEventKind.AttackConfirmed)
                .Select(item => (item.Size.Width, item.Size.Height)), Is.EqualTo(new[] { (3, 1), (4, 1) }));
            Assert.That(signals.Single(item => item.Kind == PuzzleEventKind.RivalDelayed).DurationTicks, Is.EqualTo(70));
            Assert.That(session.NextPressureVolleyTick, Is.EqualTo(130));
        }

        [Test]
        public void GarbageRectanglesAndCellOccupancyStayAlignedThroughFallAndConversion()
        {
            var board = Board("CCACMZ");
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 2), 0, 3, 0, entering: true), Is.True);
            var session = Start(board);
            var rectangleId = session.ReadGarbage(0).Id;

            for (var tick = 0; tick < 45; tick++)
            {
                if (tick == 10)
                    Assert.That(Swap(session, 2, 3), Is.True);
                session.AdvanceOneTick();

                var covered = new HashSet<(int Column, int Row)>();
                for (var index = 0; index < session.GarbageCount; index++)
                {
                    var block = session.ReadGarbage(index);
                    Assert.That(block.Id, Is.EqualTo(rectangleId));
                    for (var x = block.Position.ColumnIndex; x < block.Position.ColumnIndex + block.Size.Width; x++)
                    for (var y = block.Position.RowIndex; y < block.Position.RowIndex + block.Size.Height; y++)
                        Assert.That(covered.Add((x, y)), Is.True, "Garbage footprints must not overlap.");
                }
                for (var x = 0; x < PuzzleConfig.ColumnCount; x++)
                for (var y = 0; y < PuzzleConfig.StorageRows; y++)
                    Assert.That(board.ReadPanel(x, y).IsGarbage, Is.EqualTo(covered.Contains((x, y))), $"cell {x},{y}, tick {tick}");
            }

            Assert.That(session.ConvertedLayers, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void ClosingAChainDelaysPressureBeforeItsScheduledVolleyOnTheSameTick()
        {
            const int clearAndCloseTick = SwapTicks + 8 + 4 * 2;
            var pressure = CreatePressureSettings(clearAndCloseTick / 60.0, 14, 10, 7.5, 45, 90, 1.25, 2);
            var session = Start(Board("CZ....", "CV....", "AC....", "CM...."), opponent: pressure);
            Assert.That(Swap(session, 0, 1, 2), Is.True);

            Advance(session, clearAndCloseTick);

            var events = Events(session);
            Assert.That(events.Single(item => item.Kind == PuzzleEventKind.AttackConfirmed).Tick, Is.EqualTo(clearAndCloseTick));
            Assert.That(events.Any(item => item.Kind == PuzzleEventKind.IncomingAttack), Is.False);
            Assert.That(session.NextPressureVolleyTick, Is.EqualTo(clearAndCloseTick + 30));
            Advance(session, 30);
            Assert.That(session.ReadPendingAttack(0).ReadyTick, Is.EqualTo(clearAndCloseTick + 30 + 75));
        }

        [Test]
        public void PanelsRevealedAboveTheVisibleBoardFallIntoTheBoard()
        {
            var rows = Enumerable.Range(0, 11)
                .Select(row => new[] { "CAM...", "AMZ...", "MZV...", "ZVC...", "VCA..." }[row % 5])
                .Append("CCC...").ToArray();
            var board = Board(rows);
            Assert.That(board.TryAddGarbage(new GarbageSize(3, 1), 0, 12, 0), Is.True);
            var session = Start(board);

            Advance(session, 1 + TripleTicks + ConversionTicks + HoverTicks + FallTicks);

            Assert.That(session.ConvertedLayers, Is.EqualTo(1));
            for (var column = 0; column < 3; column++)
            {
                Assert.That(board.ReadPanel(column, 12).Id, Is.Zero);
                Assert.That(session.ReadPanel(column, 11).Id, Is.GreaterThan(0));
            }
        }

        [Test]
        public void SnapshotReflectsClearedCauseWithoutChangingAnAlreadyPublishedSnapshot()
        {
            var board = Board("CCC...", "A.....");
            var match = new List<BoardPosition> { new(0, 0), new(1, 0), new(2, 0) };
            var events = new List<PuzzleEvent>();
            board.BeginClear(match, 1, 0, Config(), new PanelRowGenerator(1), events);
            board.CompletePanels(TripleTicks, events);
            var preview = new PanelKind[PuzzleConfig.ColumnCount];
            var before = board.GetSnapshot(preview);
            Assert.That(before.GetPanel(0, 1).CarriesChain, Is.True);

            board.ClearSettledCauses();

            Assert.That(board.GetSnapshot(preview).GetPanel(0, 1).CarriesChain, Is.False);
            Assert.That(before.GetPanel(0, 1).CarriesChain, Is.True);
        }

        [Test]
        public void FrameCatchUpOffersEachLogicalTickToTheInputPresenter()
        {
            var controller = new PuzzleSessionController(Config(), 41);
            var ticks = new List<long>();
            controller.AdvanceFrame(.10, () => ticks.Add(controller.Session.Tick));
            Assert.That(ticks, Is.EqualTo(new long[] { 1, 2, 3, 4, 5, 6 }));
        }

        private static SurvivalPressureSettings CreatePressureSettings(double firstVolleySeconds,
            double earlyIntervalSeconds, double middleIntervalSeconds, double lateIntervalSeconds,
            double middleStageSeconds, double lateStageSeconds, double warningSeconds, double counterLimitSeconds,
            double? firstWarningSeconds = null, double gapSeconds = 0) =>
            new(firstVolleySeconds, earlyIntervalSeconds, middleIntervalSeconds, lateIntervalSeconds,
                middleStageSeconds, lateStageSeconds,
                new GarbageDeliverySettings(warningSeconds, firstWarningSeconds ?? warningSeconds, gapSeconds),
                counterLimitSeconds, counterTicksPerCell: 10, queueAdmissionLimit: 12, firstVolleyComboPanels: 4,
                earlyComboMaximum: 5, middleComboMaximum: 7, lateComboMaximum: 9, middleChainPercent: 50,
                lateChainPercent: 75, middleChainDepth: 2, lateMaximumChainDepth: 4);

        private static PuzzleConfig Config(SurvivalPressureSettings opponent = null) => new(5, 8, FallTicks, .20, .04,
            30, .7, 2, .45, .10, .65, .15, .35, 1.50, 10, 20, 50, SwapTicks, HoverTicks, HoverTicks, 2,
            ConversionTicks, 8, opponent);

        private static PuzzleSession Start(BoardState board, int seed = 42, SurvivalPressureSettings opponent = null) =>
            new(Config(opponent), seed, board);

        private static bool Swap(PuzzleSession session, int from, int to, int row = 0) =>
            session.TrySwap(new BoardPosition(from, row), new BoardPosition(to, row));

        private static void Advance(PuzzleSession session, int ticks)
        {
            for (var tick = 0; tick < ticks; tick++)
                session.AdvanceOneTick();
        }

        private static List<PuzzleEvent> Events(PuzzleSession session)
        {
            var events = new List<PuzzleEvent>();
            session.DrainEvents(events);
            return events;
        }

        private static BoardState Board(params string[] rows)
        {
            var panels = new PanelKind[PuzzleConfig.ColumnCount, PuzzleConfig.RowCount];
            const string symbols = ".CAMZV";
            for (var row = 0; row < rows.Length; row++)
            for (var column = 0; column < PuzzleConfig.ColumnCount; column++)
                panels[column, row] = (PanelKind)symbols.IndexOf(rows[row][column]);
            return new BoardState(panels);
        }
    }
}
