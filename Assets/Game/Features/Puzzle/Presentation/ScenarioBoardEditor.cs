using System;
using System.Linq;
using ChainFall.Features.Puzzle.Domain;

namespace ChainFall.Features.Puzzle.Presentation
{
    internal enum BoardBrush { Empty, Coral, Amber, Mint, Azure, Violet, Shock, Locked, NormalGarbage, MetalGarbage, ChainedGarbage }

    internal sealed class ScenarioBoardEditor
    {
        private readonly ScenarioSetup _setup;

        internal ScenarioBoardEditor(ScenarioSetup setup) => _setup = setup;

        public string ReadCell(int column, int row)
        {
            foreach (var block in _setup.Garbage)
                if (Contains(block, column, row))
                    return block.Kind switch { GarbageKind.Normal => "G", GarbageKind.Metal => "MT", _ => "CH" };
            var symbol = ReadRow(row)[column];
            return _setup.Locks.Any(item => item.Column == column && item.Row == row) ? $"{symbol}*" : symbol.ToString();
        }

        public bool TryPaint(int column, int row, BoardBrush brush, PanelKind lockedKind, int width, int height, out string error)
        {
            error = null;
            if ((uint)column >= PuzzleConfig.ColumnCount || (uint)row >= PuzzleConfig.RowCount)
                return false;
            if (brush == BoardBrush.Locked && lockedKind is not (PanelKind.Coral or PanelKind.Amber or PanelKind.Mint or PanelKind.Azure or PanelKind.Violet or PanelKind.Shock))
            {
                error = "Selecciona un tipo válido para el Locked Panel.";
                return false;
            }
            if (brush >= BoardBrush.NormalGarbage)
            {
                var kind = (GarbageKind)((int)brush - (int)BoardBrush.NormalGarbage);
                var size = new GarbageSize(width, height, kind);
                if (!size.IsValid || column + width > PuzzleConfig.ColumnCount || row + height > PuzzleConfig.RowCount)
                {
                    error = "El rectángulo supera el área jugable.";
                    return false;
                }
                for (var y = row; y < row + height; y++)
                for (var x = column; x < column + width; x++)
                    if (ReadCell(x, y) != ".")
                    {
                        error = "El rectángulo se solapa con otra pieza.";
                        return false;
                    }
                _setup.Garbage = _setup.Garbage.Append(new ScenarioGarbage
                    { Column = column, Row = row, Width = width, Height = height, Kind = kind }).ToArray();
                _setup.UseCustomBoard = true;
                return true;
            }

            var hit = Array.FindIndex(_setup.Garbage, block => Contains(block, column, row));
            if (hit >= 0)
            {
                if (brush != BoardBrush.Empty)
                {
                    error = "Borra primero el rectángulo completo.";
                    return false;
                }
                _setup.Garbage = _setup.Garbage.Where((block, index) => index != hit).ToArray();
                _setup.UseCustomBoard = true;
                return true;
            }

            var rows = Enumerable.Range(0, PuzzleConfig.RowCount).Select(ReadRow).ToArray();
            var panels = rows[row].ToCharArray();
            var kindToPlace = brush == BoardBrush.Locked ? lockedKind : (PanelKind)brush;
            panels[column] = ScenarioSetup.PanelCode(kindToPlace);
            rows[row] = new string(panels);
            _setup.BoardRows = rows;
            _setup.Locks = _setup.Locks.Where(item => item.Column != column || item.Row != row).ToArray();
            if (brush == BoardBrush.Locked)
                _setup.Locks = _setup.Locks.Append(new ScenarioLock { Column = column, Row = row }).ToArray();
            _setup.UseCustomBoard = true;
            return true;
        }

        private string ReadRow(int row) => row < _setup.BoardRows.Length ? _setup.BoardRows[row] : "......";

        private static bool Contains(ScenarioGarbage block, int column, int row) =>
            column >= block.Column && column < block.Column + block.Width &&
            row >= block.Row && row < block.Row + block.Height;
    }
}
