using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;

namespace ChainFall.Tests.EditMode
{
    public sealed class MatchAuthorityTests
    {
        private static readonly BoardPosition SwapFrom = new(0, 2);
        private static readonly BoardPosition SwapTo = new(1, 2);
        private static readonly GarbageDeliverySettings Delivery = new(1.25, 1.5, .4);

        [Test]
        public void ReplayRestoresMidSwapAndRejectsCorruption()
        {
            var config = CompetitionConfig();
            var original = MatchAuthority.CreateVersus(config, 7, 7, Delivery);
            Assert.IsTrue(original.TrySubmit(ParticipantSlot.First, PuzzleCommand.Swap(SwapFrom, SwapTo)));
            original.AdvanceOneTick();
            var replay = original.CaptureReplay();
            Assert.IsTrue(MatchAuthority.TryRestoreReplay(replay, config, Delivery, out var copy));
            for (var tick = 0; tick < 150; tick++)
            {
                copy.AdvanceOneTick();
                original.AdvanceOneTick();
                CollectionAssert.AreEqual(original.CompetitiveHash(), copy.CompetitiveHash());
            }
            replay[32] ^= 1;
            Assert.IsFalse(MatchAuthority.TryRestoreReplay(replay, config, Delivery, out _));
        }

        [Test]
        public void CompetitiveOpeningsVaryAndConversionDoesNotConsumeRowRandomness()
        {
            var varied = false;
            for (var seed = 0; seed < 50; seed++)
            {
                var first = new PanelRowGenerator(seed);
                var second = new PanelRowGenerator(seed);
                var board = first.CreateBoard(5);
                first.ChooseConversion();
                CollectionAssert.AreEqual(second.CreatePreview(second.CreateBoard(5)), first.CreatePreview(board));
                var match = MatchAuthority.CreateVersus(CompetitionConfig(), seed, seed, Delivery);
                var local = match.ReadBoard(ParticipantSlot.First);
                varied |= local.ReadPanel(0, 0).Kind != local.ReadPanel(1, 0).Kind;
                for (var column = 0; column < 6; column++)
                    Assert.AreEqual(local.ReadPanel(column, 0).Kind, match.ReadBoard(ParticipantSlot.Second).ReadPanel(column, 0).Kind);
            }
            Assert.IsTrue(varied);
        }

        private static PuzzleConfig CompetitionConfig() =>
            new(5, 8, 2, .2, .04, 30, .7, 2, .45, .1, .65, .15, .35, 1.5, 10, 20, 50);

        [Test]
        public void InvalidRequestsLeaveBothBoardsAndTheirEventStreamsUnchanged()
        {
            var match = CreateVersus(ComboBoard(), ComboBoard());
            var first = match.ReadBoard(ParticipantSlot.First);
            var second = match.ReadBoard(ParticipantSlot.Second);
            var firstPanelId = first.ReadPanel(0, 2).Id;
            var secondPanelId = second.ReadPanel(0, 2).Id;
            var swap = PuzzleCommand.Swap(SwapFrom, SwapTo);

            Assert.That(match.TrySubmit(default, swap), Is.False);
            Assert.That(match.TrySubmit(ParticipantSlot.First, default), Is.False);
            Assert.That(match.TrySubmit(ParticipantSlot.First, PuzzleCommand.Raise(-1)), Is.False);
            Assert.That(match.TrySubmit(ParticipantSlot.First, PuzzleCommand.Swap(new BoardPosition(-1, 2), SwapTo)), Is.False);
            Assert.That(ReadEvents(match, ParticipantSlot.First), Is.Empty);
            Assert.That(ReadEvents(match, ParticipantSlot.Second), Is.Empty);

            Assert.That(match.TrySubmit(ParticipantSlot.First, swap), Is.True);
            Assert.That(match.TrySubmit(ParticipantSlot.First, swap), Is.False);
            Assert.That(first.ReadPanel(1, 2).Id, Is.EqualTo(firstPanelId));
            Assert.That(second.ReadPanel(0, 2).Id, Is.EqualTo(secondPanelId));
            Assert.That(ReadEvents(match, ParticipantSlot.First).Select(item => item.Kind),
                Is.EqualTo(new[] { PuzzleEventKind.Swap }));
            Assert.That(ReadEvents(match, ParticipantSlot.Second), Is.Empty);
        }

        [Test]
        public void BothBoardsExchangeRuleDerivedGarbageAfterResolvingTheSameTick()
        {
            var match = CreateVersus(ComboBoard(), ComboBoard());

            Assert.That(match.TrySubmit(ParticipantSlot.Second, PuzzleCommand.Swap(SwapFrom, SwapTo)), Is.True);
            Assert.That(match.TrySubmit(ParticipantSlot.First, PuzzleCommand.Swap(SwapFrom, SwapTo)), Is.True);
            Advance(match, 19);
            Assert.That(match.ReadBoard(ParticipantSlot.First).PendingAttackCount, Is.Zero);
            Assert.That(match.ReadBoard(ParticipantSlot.Second).PendingAttackCount, Is.Zero);

            match.AdvanceOneTick();

            foreach (var slot in new[] { ParticipantSlot.First, ParticipantSlot.Second })
            {
                var board = match.ReadBoard(slot);
                Assert.That(board.Score, Is.EqualTo(60));
                Assert.That(board.PendingAttackCount, Is.EqualTo(1));
                var attack = board.ReadPendingAttack(0);
                Assert.That((attack.Size.Width, attack.Size.Height, attack.ReadyTick), Is.EqualTo((3, 1, 110L)));
                var events = ReadEvents(match, slot);
                var sentIndex = events.FindIndex(item => item.Kind == PuzzleEventKind.AttackConfirmed);
                var receivedIndex = events.FindIndex(item => item.Kind == PuzzleEventKind.IncomingAttack);
                Assert.That(sentIndex, Is.GreaterThanOrEqualTo(0));
                Assert.That(receivedIndex, Is.GreaterThan(sentIndex));
                Assert.That(events[sentIndex].Tick, Is.EqualTo(20));
            }

            Advance(match, 90);
            foreach (var slot in new[] { ParticipantSlot.First, ParticipantSlot.Second })
            {
                Assert.That(match.ReadBoard(slot).PendingAttackCount, Is.Zero);
                Assert.That(ReadEvents(match, slot).Count(item => item.Kind == PuzzleEventKind.GarbageEntered), Is.EqualTo(1));
            }
        }

        [TestCase(false, VersusOutcome.FirstWins)]
        [TestCase(true, VersusOutcome.Draw)]
        public void OneAuthorityResolvesTopOutAfterAdvancingBothBoards(bool bothLose, VersusOutcome expected)
        {
            var match = CreateVersus(bothLose ? TallBoard() : ComboBoard(), TallBoard());
            Advance(match, 121);
            Assert.That(match.VersusResult, Is.EqualTo(expected));
            var finalTick = match.ReadBoard(ParticipantSlot.First).Tick;
            Assert.That(match.ReadBoard(ParticipantSlot.Second).Tick, Is.EqualTo(finalTick));
            Assert.That(match.TrySubmit(ParticipantSlot.First, PuzzleCommand.Swap(SwapFrom, SwapTo)), Is.False);
            Advance(match, 5);
            Assert.That(match.ReadBoard(ParticipantSlot.First).Tick, Is.EqualTo(finalTick));
        }

        [Test]
        public void ARecordedCommandStreamReproducesPanelsEventsScoreAndFinalResult()
        {
            var first = CreateVersus(ComboBoard(), TallBoard());
            var second = CreateVersus(ComboBoard(), TallBoard());
            var slots = new[] { ParticipantSlot.First, ParticipantSlot.Second };
            var tape = new[] {
                (Tick: 0, Slot: ParticipantSlot.First, Command: PuzzleCommand.Swap(SwapFrom, SwapTo)),
                (Tick: 38, Slot: ParticipantSlot.First, Command: PuzzleCommand.Raise())
            };
            for (var tick = 0; tick < 125; tick++)
            {
                foreach (var step in tape.Where(item => item.Tick == tick))
                {
                    Assert.That(first.TrySubmit(step.Slot, step.Command), Is.True);
                    Assert.That(second.TrySubmit(step.Slot, step.Command), Is.True);
                }
                first.AdvanceOneTick();
                second.AdvanceOneTick();
                foreach (var slot in slots)
                {
                    Assert.That(DomainTrace(first, slot), Is.EqualTo(DomainTrace(second, slot)), $"slot {slot}, tick {tick}");
                    Assert.That(ReadEvents(first, slot), Is.EqualTo(ReadEvents(second, slot)), $"events at tick {tick}");
                }
            }
            Assert.That(first.VersusResult, Is.EqualTo(VersusOutcome.FirstWins));
            Assert.That(second.VersusResult, Is.EqualTo(first.VersusResult));
        }

        [Test]
        public void MatchRandomUsesThePcgReferenceSequenceAndCanRestoreItsState()
        {
            var random = new MatchRandom(42, 54);
            var independent = new MatchRandom(42, 55);
            var reference = new uint[] { 0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e };
            var savedState = random.State;
            Assert.That(reference.Select(_ => random.NextUInt()).ToArray(), Is.EqualTo(reference));
            random.RestoreState(savedState);
            Assert.That(random.NextUInt(), Is.EqualTo(reference[0]));
            Assert.That(independent.NextUInt(), Is.Not.EqualTo(reference[0]));
        }

        private static object[] DomainTrace(MatchAuthority match, ParticipantSlot participant)
        {
            var board = match.ReadBoard(participant);
            return new object[] {
                board.Tick, board.Score, board.Status, board.RiseFraction, board.DangerFraction,
                board.StopFraction, board.InsertedRows, board.BestChain, board.ConvertedLayers,
                Enumerable.Range(0, PuzzleConfig.ColumnCount).Select(board.ReadPreview).ToArray(),
                (from row in Enumerable.Range(0, PuzzleConfig.RowCount)
                 from column in Enumerable.Range(0, PuzzleConfig.ColumnCount)
                 select board.ReadPanel(column, row)).ToArray(),
                Enumerable.Range(0, board.GarbageCount).Select(board.ReadGarbage).ToArray(),
                Enumerable.Range(0, board.PendingAttackCount).Select(board.ReadPendingAttack).ToArray()
            };
        }

        private static List<PuzzleEvent> ReadEvents(MatchAuthority match, ParticipantSlot participant)
        {
            var events = new List<PuzzleEvent>();
            match.DrainEvents(participant, events);
            return events;
        }

        private static MatchAuthority CreateVersus(BoardState first, BoardState second)
        {
            var config = new PuzzleConfig(5, 8, 2, .2, .04, 30, .7, 2, .45, .1, .65, .15, .35, 1.5,
                10, 20, 50, hoverTicks: 3, minHoverTicks: 3, popIntervalTicks: 2, conversionTicks: 6);
            return MatchAuthority.CreateVersus(config, 40, 41, Delivery, first, second);
        }

        private static BoardState ComboBoard()
        {
            var cells = new PanelKind[PuzzleConfig.ColumnCount, PuzzleConfig.RowCount];
            for (var row = 0; row < 4; row++)
            {
                cells[0, row] = row == 2 ? PanelKind.Amber : PanelKind.Coral;
                cells[1, row] = new[] { PanelKind.Azure, PanelKind.Violet, PanelKind.Coral, PanelKind.Mint }[row];
            }
            return new BoardState(cells);
        }

        private static BoardState TallBoard()
        {
            var tiles = new PanelKind[PuzzleConfig.ColumnCount, PuzzleConfig.RowCount];
            for (var row = 0; row < PuzzleConfig.RowCount; row++)
                tiles[0, row] = row % 2 == 0 ? PanelKind.Coral : PanelKind.Azure;
            return new BoardState(tiles);
        }

        private static void Advance(MatchAuthority match, int ticks)
        {
            for (var tick = 0; tick < ticks; tick++)
                match.AdvanceOneTick();
        }
    }
}
