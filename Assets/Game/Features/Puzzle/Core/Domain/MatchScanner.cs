using System;
using System.Collections.Generic;
using static ChainFall.Features.Puzzle.Domain.PuzzleConfig;

namespace ChainFall.Features.Puzzle.Domain
{
    internal sealed class MatchScanner
    {
        private readonly bool[,] _matched = new bool[ColumnCount, RowCount];
        public PanelKind[,] Eligible { get; } = new PanelKind[ColumnCount, RowCount];

        public int Scan(PanelKind[,] panels, List<BoardPosition> positions)
        {
            positions.Clear();
            Array.Clear(_matched, 0, _matched.Length);
            MarkLines(panels, true);
            MarkLines(panels, false);
            for (var row = RowCount - 1; row >= 0; row--)
            for (var column = 0; column < ColumnCount; column++)
                if (_matched[column, row])
                    positions.Add(new BoardPosition(column, row));
            return positions.Count;
        }

        private void MarkLines(PanelKind[,] panels, bool horizontal)
        {
            var lines = horizontal ? RowCount : ColumnCount;
            var length = horizontal ? ColumnCount : RowCount;
            for (var line = 0; line < lines; line++)
            for (var start = 0; start < length;)
            {
                var kind = horizontal ? panels[start, line] : panels[line, start];
                var end = start + 1;
                while (kind != PanelKind.Empty && end < length &&
                    (horizontal ? panels[end, line] : panels[line, end]) == kind)
                    end++;
                if (end - start >= 3)
                    for (var i = start; i < end; i++)
                        _matched[horizontal ? i : line, horizontal ? line : i] = true;
                start = end;
            }
        }
    }
}
