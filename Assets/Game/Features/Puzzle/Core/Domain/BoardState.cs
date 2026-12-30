using System.IO;
using System;
using System.Collections.Generic;
using static ChainFall.Features.Puzzle.Domain.PuzzleConfig;

namespace ChainFall.Features.Puzzle.Domain
{
    internal sealed class BoardState
    {
        private struct Cell
        {
            public PanelKind Kind;
            public int PanelId;
            public int GarbageId;
            public int Cause;
            public int LockedClearBatches;
            public PanelPhase Phase;
            public BoardPosition From;
            public long StartTick;
            public long EndTick;
            public long ReleaseTick;
            public long InsertionTick;
            public bool IsEmpty => PanelId == 0 && GarbageId == 0;
            public bool CanParticipateInMatch => PanelId != 0 && Phase == PanelPhase.Stable;
        }

        private sealed class GarbageBlock
        {
            public int Id;
            public int Column;
            public int Row;
            public int Width;
            public int Height;
            public GarbageKind Kind;
            public int Cause;
            public GarbagePhase Phase;
            public int FromRow;
            public long StartTick;
            public long EndTick;
            public int RevealColors;
            public long RevealTick;
            public GarbageBlock Copy() => (GarbageBlock)MemberwiseClone();

            public bool IsDelivery;
        }

        private Cell[,] _cells = new Cell[ColumnCount, StorageRows];
        private MatchScanner _scanner = new();
        private List<GarbageBlock> _garbage = new();
        private HashSet<int> _conversionTargets = new();
        private int _nextId;
        private BoardSnapshot _snapshot;

        public BoardState(PanelKind[,] initial)
        {
            if (initial.GetLength(0) != ColumnCount || initial.GetLength(1) != RowCount)
                throw new ArgumentException("Invalid initial board dimensions.", nameof(initial));
            for (var row = 0; row < RowCount; row++)
            for (var column = 0; column < ColumnCount; column++)
                _cells[column, row] = NewPanel(initial[column, row]);
        }

        internal BoardState Copy()
        {
            var copy = (BoardState)MemberwiseClone();
            copy._cells = (Cell[,])_cells.Clone();
            copy._garbage = _garbage.ConvertAll(block => block.Copy());
            copy._scanner = new MatchScanner();
            copy._conversionTargets = new HashSet<int>();
            copy._snapshot = null;
            return copy;
        }

        public long InsertedRows { get; private set; }
        public int GarbageCount => _garbage.Count;
        public bool IsTopOccupied => HasOccupantAtOrAbove(RowCount - 1);
        public bool IsNearTop => HasOccupantAtOrAbove(RowCount - 2);

        public bool HasPanelOrGarbageMotion
        {
            get
            {
                foreach (var block in _garbage)
                    if (block.Phase != GarbagePhase.Resting)
                        return true;
                foreach (var cell in _cells)
                    if (cell.Phase != PanelPhase.Stable)
                        return true;
                return false;
            }
        }

        public bool HasUnsettledBoardChanges
        {
            get
            {
                foreach (var block in _garbage)
                    if (block.Phase != GarbagePhase.Resting)
                        return true;
                foreach (var cell in _cells)
                    if (cell.Phase is not (PanelPhase.Stable or PanelPhase.Swapping))
                        return true;
                return false;
            }
        }

        public bool HasTopOutProtection
        {
            get
            {
                foreach (var block in _garbage)
                    if (block.Phase != GarbagePhase.Resting)
                        return true;
                foreach (var cell in _cells)
                    if (cell.Phase is PanelPhase.Clearing or PanelPhase.Popped ||
                        (cell.Cause > 0 && cell.Phase is PanelPhase.Hovering or PanelPhase.Falling))
                        return true;
                return false;
            }
        }

        public PanelKind GetKind(int column, int row) => _cells[column, row].Kind;

        public PanelSnapshot ReadPanel(int column, int row)
        {
            var cell = _cells[column, row];
            return new PanelSnapshot(cell.Kind, cell.PanelId, cell.Phase, cell.StartTick,
                cell.EndTick, cell.From, cell.ReleaseTick, cell.GarbageId != 0, cell.Cause != 0, cell.InsertionTick, cell.LockedClearBatches);
        }

        public GarbageSnapshot ReadGarbage(int index)
        {
            var block = _garbage[index];
            return new GarbageSnapshot(block.Id, new BoardPosition(block.Column, block.Row),
                new GarbageSize(block.Width, block.Height, block.Kind), block.Phase, block.StartTick,
                block.EndTick, block.FromRow, block.RevealColors, block.RevealTick);
        }

        public BoardSnapshot GetSnapshot(PanelKind[] preview)
        {
            if (_snapshot != null)
                return _snapshot;
            var values = new PanelSnapshot[ColumnCount, RowCount];
            for (var row = 0; row < RowCount; row++)
            for (var column = 0; column < ColumnCount; column++)
                values[column, row] = ReadPanel(column, row);
            return _snapshot = new BoardSnapshot(values, preview, InsertedRows);
        }

        public bool HasSwapInColumns(int firstColumn, int width)
        {
            for (var column = firstColumn; column < firstColumn + width; column++)
            for (var row = 0; row < RowCount; row++)
                if (_cells[column, row].Phase == PanelPhase.Swapping)
                    return true;
            return false;
        }

        public bool CanSwap(BoardPosition first, BoardPosition second)
        {
            if (!AreNeighbors(first, second))
                return false;
            var a = _cells[first.ColumnIndex, first.RowIndex];
            var b = _cells[second.ColumnIndex, second.RowIndex];
            return (a.PanelId != 0 || b.PanelId != 0) && IsSwappable(first) && IsSwappable(second);
        }

        public bool TrySwap(BoardPosition first, BoardPosition second, long tick, int duration)
        {
            if (!CanSwap(first, second))
                return false;

            var a = _cells[first.ColumnIndex, first.RowIndex];
            var b = _cells[second.ColumnIndex, second.RowIndex];
            BeginSwap(ref a, first, tick, duration);
            BeginSwap(ref b, second, tick, duration);
            _cells[first.ColumnIndex, first.RowIndex] = b;
            _cells[second.ColumnIndex, second.RowIndex] = a;
            _snapshot = null;
            return true;
        }

        public void Insert(PanelKind[] nextRow, long tick)
        {
            for (var column = 0; column < ColumnCount; column++)
            {
                for (var row = RowCount - 1; row > 0; row--)
                {
                    var cell = _cells[column, row - 1];
                    if (cell.Phase == PanelPhase.Swapping)
                        cell.From = new BoardPosition(cell.From.ColumnIndex, cell.From.RowIndex + 1);
                    _cells[column, row] = cell;
                }
                _cells[column, 0] = NewPanel(nextRow[column]);
                _cells[column, 0].InsertionTick = tick;
            }

            foreach (var block in _garbage)
                block.Row++;
            InsertedRows++;
            _snapshot = null;
        }

        public bool CanAddGarbage(GarbageSize size, int column, int row)
        {
            if (!size.IsValid || column < 0 || column > ColumnCount - size.Width ||
                row < 0 || row > StorageRows - size.Height)
                return false;

            for (var y = row; y < row + size.Height; y++)
            for (var x = column; x < column + size.Width; x++)
                if (!_cells[x, y].IsEmpty || _cells[x, y].Phase != PanelPhase.Stable)
                    return false;

            return true;
        }

        public bool TryAddGarbage(GarbageSize size, int column, int row, long tick, bool entering = false)
        {
            if (!CanAddGarbage(size, column, row))
                return false;

            var block = new GarbageBlock
            {
                Id = ++_nextId, Column = column, Row = row, Width = size.Width, Height = size.Height, Kind = size.Kind,
                StartTick = tick, EndTick = tick, FromRow = row,
                Phase = entering ? GarbagePhase.Falling : GarbagePhase.Resting, IsDelivery = entering
            };
            _garbage.Add(block);
            WriteFootprint(block, block.Id);
            _snapshot = null;
            return true;
        }

        public void CompletePanels(long tick, List<PuzzleEvent> events)
        {
            for (var row = 0; row < RowCount; row++)
            for (var column = 0; column < ColumnCount; column++)
            {
                ref var cell = ref _cells[column, row];
                var position = new BoardPosition(column, row);
                if (cell.Phase == PanelPhase.Clearing && tick >= cell.EndTick)
                {
                    cell.Phase = PanelPhase.Popped;
                    events.Add(new PuzzleEvent(PuzzleEventKind.Pop, tick, position, cell.Kind, entityId: cell.PanelId));
                    _snapshot = null;
                }
                if (cell.Phase == PanelPhase.Popped && tick >= cell.ReleaseTick)
                {
                    var cause = cell.Cause;
                    cell = default;
                    MarkPanelsAbove(column, row, cause);
                    _snapshot = null;
                }
                if (cell.Phase == PanelPhase.Swapping && tick >= cell.EndTick)
                {
                    cell.Phase = PanelPhase.Stable;
                    _snapshot = null;
                }
            }
        }

        public bool AdvanceGravity(long tick, int hoverTicks, int fallTicks, List<PuzzleEvent> events)
        {
            var deliveryLanded = false;
            for (var row = 1; row < StorageRows; row++)
            {
                deliveryLanded |= AdvanceGarbageAtRow(row, tick, fallTicks, events);
                for (var column = 0; column < ColumnCount; column++)
                    AdvancePanel(column, row, tick, hoverTicks, fallTicks, events);
            }
            for (var column = 0; column < ColumnCount; column++)
                AdvancePanel(column, 0, tick, hoverTicks, fallTicks, events);
            return deliveryLanded;
        }

        public int ScanMatches(List<BoardPosition> positions, bool allowLockedPanels = false)
        {
            for (var row = 0; row < RowCount; row++)
            for (var column = 0; column < ColumnCount; column++)
            {
                var cell = _cells[column, row];
                _scanner.Eligible[column, row] = cell.CanParticipateInMatch && (allowLockedPanels || cell.LockedClearBatches == 0)
                    ? cell.Kind : PanelKind.Empty;
            }
            return _scanner.Scan(_scanner.Eligible, positions);
        }

        public int CauseAt(BoardPosition position) => _cells[position.ColumnIndex, position.RowIndex].Cause;

        public bool HasCause(int cause)
        {
            foreach (var cell in _cells)
                if (cell.Cause == cause)
                    return true;
            foreach (var block in _garbage)
                if (block.Cause == cause)
                    return true;
            return false;
        }

        public void MergeCause(int source, int target)
        {
            for (var row = 0; row < StorageRows; row++)
            for (var column = 0; column < ColumnCount; column++)
                if (_cells[column, row].Cause == source)
                    _cells[column, row].Cause = target;
            _snapshot = null;
            foreach (var block in _garbage)
                if (block.Cause == source)
                    block.Cause = target;
        }

        public void BeginClear(List<BoardPosition> positions, int cause, long tick, PuzzleConfig config,
            PanelRowGenerator generator, List<PuzzleEvent> events)
        {
            var releaseTick = tick + config.PopTick(positions.Count);
            for (var index = 0; index < positions.Count; index++)
            {
                var position = positions[index];
                ref var cell = ref _cells[position.ColumnIndex, position.RowIndex];
                cell.Phase = PanelPhase.Clearing;
                cell.Cause = cause;
                cell.StartTick = tick;
                cell.EndTick = tick + config.PopTick(index + 1);
                cell.ReleaseTick = releaseTick;
                events.Add(new PuzzleEvent(PuzzleEventKind.ClearStarted, tick, position, cell.Kind, durationTicks: config.ClearTicks, entityId: cell.PanelId));
            }
            if (config.Rules.EnableGarbageConversion)
                BeginConversions(positions, cause, tick, releaseTick, releaseTick + config.ConversionTicks,
                    config.Rules.EnableClassicGarbagePropagation, generator, events);
            _snapshot = null;
        }

        public int CompleteConversions(long tick, List<PuzzleEvent> events)
        {
            var convertedLayers = 0;
            for (var index = _garbage.Count - 1; index >= 0; index--)
            {
                var block = _garbage[index];
                if (block.Phase != GarbagePhase.Converting || tick < block.EndTick)
                    continue;
                var row = block.Row;
                var size = new GarbageSize(block.Width, 1, block.Kind);
                for (var column = block.Column; column < block.Column + block.Width; column++)
                {
                    var color = PanelKinds.ReadRevealedKind(block.RevealColors, column - block.Column);
                    var panel = NewPanel(color);
                    panel.Cause = block.Cause;
                    _cells[column, row] = panel;
                }
                events.Add(new PuzzleEvent(PuzzleEventKind.GarbageConverted, tick,
                    new BoardPosition(block.Column, row), size: size, entityId: block.Id));
                convertedLayers++;
                block.Row++;
                block.Height--;
                block.Phase = GarbagePhase.Resting;
                block.RevealColors = 0;
                if (block.Height == 0)
                    _garbage.RemoveAt(index);
                _snapshot = null;
            }
            return convertedLayers;
        }

        public void ClearSettledCauses()
        {
            for (var row = 0; row < StorageRows; row++)
            for (var column = 0; column < ColumnCount; column++)
            {
                ref var cell = ref _cells[column, row];
                if (!cell.CanParticipateInMatch || cell.Cause == 0)
                    continue;
                cell.Cause = 0;
                _snapshot = null;
            }
        }

        private static void BeginSwap(ref Cell cell, BoardPosition from, long tick, int duration)
        {
            cell.Phase = PanelPhase.Swapping;
            cell.From = from;
            cell.StartTick = tick;
            cell.EndTick = tick + duration;
        }

        private bool IsSwappable(BoardPosition position)
        {
            var (column, row) = position;
            var cell = _cells[column, row];
            if (cell.GarbageId != 0 || cell.Phase != PanelPhase.Stable || cell.LockedClearBatches != 0)
                return false;
            if (row > 0)
            {
                var below = _cells[column, row - 1];
                if (below.Phase == PanelPhase.Falling && below.From.RowIndex == row)
                    return false;
            }

            // A hovering tile can be prepared for by moving its eventual neighbors.
            // Keep the support hole under it reserved until it starts descending.
            return row + 1 >= RowCount || _cells[column, row + 1].Phase != PanelPhase.Hovering;
        }

        private void AdvancePanel(int column, int row, long tick, int hoverTicks, int fallTicks,
            List<PuzzleEvent> events)
        {
            ref var cell = ref _cells[column, row];
            if (cell.PanelId == 0 || cell.Phase is PanelPhase.Swapping or PanelPhase.Clearing or PanelPhase.Popped)
                return;
            if ((cell.Phase is PanelPhase.Hovering or PanelPhase.Falling) && tick < cell.EndTick)
                return;

            var below = row > 0 ? _cells[column, row - 1] : default;
            var canDescend = row > 0 && below.IsEmpty && below.Phase != PanelPhase.Swapping;

            if (cell.Phase == PanelPhase.Stable && (canDescend || below.Phase == PanelPhase.Hovering))
            {
                cell.Phase = PanelPhase.Hovering;
                cell.StartTick = tick;
                cell.EndTick = below.Phase == PanelPhase.Hovering ? below.EndTick : tick + hoverTicks;
                if (cell.Cause == 0)
                    cell.Cause = below.Cause;
            }
            else if (canDescend)
            {
                cell.Phase = PanelPhase.Falling;
                cell.From = new BoardPosition(column, row);
                cell.StartTick = tick;
                cell.EndTick = tick + fallTicks;
                _cells[column, row - 1] = cell;
                cell = default;
            }
            else if (cell.Phase != PanelPhase.Stable)
            {
                if (cell.Phase == PanelPhase.Falling)
                    events.Add(new PuzzleEvent(PuzzleEventKind.Land, tick, new BoardPosition(column, row), cell.Kind, entityId: cell.PanelId));
                cell.Phase = PanelPhase.Stable;
            }
            else
            {
                return;
            }

            _snapshot = null;
        }

        private bool AdvanceGarbageAtRow(int row, long tick, int fallTicks, List<PuzzleEvent> events)
        {
            var deliveryLanded = false;
            foreach (var block in _garbage)
            {
                if (block.Row != row || block.Phase == GarbagePhase.Converting || tick < block.EndTick)
                    continue;
                var supported = false;
                var settledSupport = false;
                for (var column = block.Column; column < block.Column + block.Width; column++)
                {
                    var below = _cells[column, row - 1];
                    if (below.IsEmpty && below.Phase != PanelPhase.Swapping)
                        continue;
                    supported = true;
                    if (below.Phase is not (PanelPhase.Hovering or PanelPhase.Falling))
                    {
                        settledSupport = true;
                        break;
                    }
                }
                if (supported)
                {
                    deliveryLanded |= LandGarbage(block, tick, events);
                    if (settledSupport)
                        block.Cause = 0;
                }
                else
                {
                    DescendGarbage(block, tick, fallTicks);
                }
            }
            if (row != 1)
                return deliveryLanded;
            foreach (var block in _garbage)
                if (block.Row == 0 && tick >= block.EndTick && block.Phase == GarbagePhase.Falling)
                {
                    deliveryLanded |= LandGarbage(block, tick, events);
                    block.Cause = 0;
                }
            return deliveryLanded;
        }

        private void DescendGarbage(GarbageBlock block, long tick, int fallTicks)
        {
            var top = block.Row + block.Height - 1;
            for (var column = block.Column; column < block.Column + block.Width; column++)
            {
                if (block.Cause != 0)
                    MarkPanelsAbove(column, top, block.Cause);
                _cells[column, top] = default;
                _cells[column, block.Row - 1] = new Cell { GarbageId = block.Id };
            }
            block.FromRow = block.Row--;
            block.StartTick = tick;
            block.EndTick = tick + fallTicks;
            block.Phase = GarbagePhase.Falling;
            _snapshot = null;
        }

        private bool LandGarbage(GarbageBlock block, long tick, List<PuzzleEvent> events)
        {
            if (block.Phase != GarbagePhase.Falling)
                return false;
            var deliveryLanded = block.IsDelivery;
            block.Phase = GarbagePhase.Resting;
            events.Add(new PuzzleEvent(PuzzleEventKind.GarbageImpact, tick,
                new BoardPosition(block.Column, block.Row), isIncomingDelivery: deliveryLanded,
                size: new GarbageSize(block.Width, block.Height, block.Kind), entityId: block.Id));
            block.IsDelivery = false;
            return deliveryLanded;
        }

        private void BeginConversions(List<BoardPosition> positions, int cause, long tick, long revealTick, long end,
            bool classicPropagation, PanelRowGenerator generator, List<PuzzleEvent> events)
        {
            _conversionTargets.Clear();
            foreach (var block in _garbage)
                if (block.Phase == GarbagePhase.Resting && TouchesMatch(block, positions))
                    _conversionTargets.Add(block.Id);

            if (classicPropagation)
                ExpandClassicConversionTargets();

            // Select targets before any type changes so one clear cannot unlock and convert a block.
            foreach (var block in _garbage)
            {
                if (!_conversionTargets.Contains(block.Id))
                    continue;
                if (block.Kind == GarbageKind.Chained)
                {
                    block.Kind = GarbageKind.Normal;
                    events.Add(new PuzzleEvent(PuzzleEventKind.GarbageUnlocked, tick,
                        new BoardPosition(block.Column, block.Row), size: new GarbageSize(block.Width, block.Height, block.Kind),
                        entityId: block.Id));
                    continue;
                }

                block.Phase = GarbagePhase.Converting;
                block.StartTick = tick;
                block.EndTick = end;
                block.Cause = cause;
                block.RevealTick = revealTick;
                block.RevealColors = 0;
                for (var offset = 0; offset < block.Width; offset++)
                    block.RevealColors |= (int)generator.ChooseConversion() << (offset * PanelKinds.BitsPerRevealedPanel);
                events.Add(new PuzzleEvent(PuzzleEventKind.GarbageConverting, tick,
                    new BoardPosition(block.Column, block.Row), size: new GarbageSize(block.Width, 1, block.Kind), entityId: block.Id));
            }
        }

        private void ExpandClassicConversionTargets()
        {
            bool expanded;
            do
            {
                expanded = false;
                foreach (var target in _garbage)
                {
                    if (!_conversionTargets.Contains(target.Id) || target.Kind == GarbageKind.Chained)
                        continue;
                    foreach (var neighbor in _garbage)
                        if (neighbor.Phase == GarbagePhase.Resting && neighbor.Kind == target.Kind &&
                            ShareEdge(target, neighbor))
                            expanded |= _conversionTargets.Add(neighbor.Id);
                }
            } while (expanded);
        }

        private static bool ShareEdge(GarbageBlock first, GarbageBlock second) =>
            ((first.Column + first.Width == second.Column || second.Column + second.Width == first.Column) &&
             first.Row < second.Row + second.Height && second.Row < first.Row + first.Height) ||
            ((first.Row + first.Height == second.Row || second.Row + second.Height == first.Row) &&
             first.Column < second.Column + second.Width && second.Column < first.Column + first.Width);

        internal void LockInitialPanel(int column, int row, int clearBatches)
        {
            ref var cell = ref _cells[column, row];
            if (cell.PanelId == 0 || clearBatches <= 0)
                throw new ArgumentException("A lock requires a playable panel and positive clear batch count.");
            cell.LockedClearBatches = clearBatches;
            _snapshot = null;
        }

        public void CountClearBatchForLockedPanels(long tick, List<PuzzleEvent> events)
        {
            for (var row = 0; row < StorageRows; row++)
            for (var column = 0; column < ColumnCount; column++)
            {
                ref var cell = ref _cells[column, row];
                if (cell.LockedClearBatches == 0)
                    continue;
                cell.LockedClearBatches--;
                _snapshot = null;
                if (cell.LockedClearBatches == 0)
                    events.Add(new PuzzleEvent(PuzzleEventKind.PanelUnlocked, tick,
                        new BoardPosition(column, row), cell.Kind, entityId: cell.PanelId));
            }
        }

        private static bool TouchesMatch(GarbageBlock block, List<BoardPosition> positions)
        {
            foreach (var position in positions)
                if (Touches(block, position))
                    return true;
            return false;
        }

        private static bool Touches(GarbageBlock block, BoardPosition cell)
        {
            var (column, row) = cell;
            return (column >= block.Column && column < block.Column + block.Width &&
                    (row == block.Row - 1 || row == block.Row + block.Height)) ||
                (row >= block.Row && row < block.Row + block.Height &&
                    (column == block.Column - 1 || column == block.Column + block.Width));
        }

        private void WriteFootprint(GarbageBlock block, int id)
        {
            for (var row = block.Row; row < block.Row + block.Height; row++)
            for (var column = block.Column; column < block.Column + block.Width; column++)
                _cells[column, row] = new Cell { GarbageId = id };
        }

        private void MarkPanelsAbove(int column, int row, int cause)
        {
            for (var y = row + 1; y < StorageRows; y++)
            {
                ref var above = ref _cells[column, y];
                if (above.IsEmpty || above.GarbageId != 0 || above.Phase is PanelPhase.Clearing or PanelPhase.Popped)
                    return;
                if (above.Cause == 0)
                    above.Cause = cause;
            }
        }

        public int GetColumnTop(int column)
        {
            var top = -1;
            for (var row = StorageRows - 1; row >= 0; row--)
            {
                if (_cells[column, row].PanelId == 0)
                    continue;
                top = row;
                break;
            }
            foreach (var block in _garbage)
                if (block.Phase != GarbagePhase.Falling && column >= block.Column && column < block.Column + block.Width)
                    top = Math.Max(top, block.Row + block.Height - 1);
            return top;
        }

        private bool HasOccupantAtOrAbove(int firstRow)
        {
            foreach (var block in _garbage)
                if (block.Phase != GarbagePhase.Falling && block.Row + block.Height - 1 >= firstRow)
                    return true;
            for (var row = firstRow; row < StorageRows; row++)
            for (var column = 0; column < ColumnCount; column++)
                if (_cells[column, row].PanelId != 0)
                    return true;
            return false;
        }

        private Cell NewPanel(PanelKind kind) => kind == PanelKind.Empty
            ? default : new Cell { Kind = kind, PanelId = ++_nextId };

        private static bool AreNeighbors(BoardPosition first, BoardPosition second) =>
            first.RowIndex == second.RowIndex && (uint)first.RowIndex < RowCount &&
            (uint)first.ColumnIndex < ColumnCount && (uint)second.ColumnIndex < ColumnCount &&
            Math.Abs(first.ColumnIndex - second.ColumnIndex) == 1;

        internal void WriteState(BinaryWriter writer)
        {
            writer.Write(_nextId);
            writer.Write(InsertedRows);
            foreach (var cell in _cells)
            {
                writer.Write(cell.PanelId);
                writer.Write(cell.GarbageId);
                var empty = cell.PanelId == 0 && cell.GarbageId == 0 && cell.Phase == PanelPhase.Stable && cell.Cause == 0;
                writer.Write(empty);
                if (empty) continue;
                writer.Write((int)cell.Kind);
                writer.Write(cell.Cause);
                writer.Write(cell.LockedClearBatches);
                writer.Write((int)cell.Phase);
                writer.Write(cell.From.ColumnIndex);
                writer.Write(cell.From.RowIndex);
                writer.Write(cell.StartTick);
                writer.Write(cell.EndTick);
                writer.Write(cell.ReleaseTick);
                writer.Write(cell.InsertionTick);
            }
            writer.Write(_garbage.Count);
            foreach (var block in _garbage)
            {
                writer.Write(block.Id);
                writer.Write(block.Column);
                writer.Write(block.Row);
                writer.Write(block.Width);
                writer.Write(block.Height);
                writer.Write((int)block.Kind);
                writer.Write(block.Cause);
                writer.Write((int)block.Phase);
                writer.Write(block.FromRow);
                writer.Write(block.StartTick);
                writer.Write(block.EndTick);
                writer.Write(block.RevealColors);
                writer.Write(block.RevealTick);
                writer.Write(block.IsDelivery);
            }
        }
    }
}
