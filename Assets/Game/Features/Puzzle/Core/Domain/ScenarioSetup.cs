using System;
using System.Collections.Generic;

namespace ChainFall.Features.Puzzle.Domain
{
    public enum PressureMode { Off, Automatic, Scheduled }

    [Serializable]
    public sealed class ScenarioSetup
    {
        public int BoardSeed = 7;
        public bool UseCustomBoard;
        public string[] BoardRows = Array.Empty<string>();
        public string Preview = "";
        public string[] GeneratedRows = Array.Empty<string>();
        public ScenarioLock[] Locks = Array.Empty<ScenarioLock>();
        public ScenarioGarbage[] Garbage = Array.Empty<ScenarioGarbage>();
        public ScheduledVolley[] Volleys = Array.Empty<ScheduledVolley>();

        internal ScenarioSetup Copy()
        {
            var copy = (ScenarioSetup)MemberwiseClone();
            copy.BoardRows = (string[])BoardRows?.Clone();
            copy.GeneratedRows = (string[])GeneratedRows?.Clone();
            copy.Locks = (ScenarioLock[])Locks?.Clone();
            copy.Garbage = (ScenarioGarbage[])Garbage?.Clone();
            copy.Volleys = (ScheduledVolley[])Volleys?.Clone();
            return copy;
        }

        internal BoardState CreateBoard(PuzzleConfig config)
        {
            if (!UseCustomBoard)
                return null;
            if (BoardRows == null || BoardRows.Length > PuzzleConfig.RowCount || Locks == null || Garbage == null)
                throw new ArgumentException("BoardRows, Locks and Garbage must describe a 6×12 board.");
            var cells = new PanelKind[PuzzleConfig.ColumnCount, PuzzleConfig.RowCount];
            for (var row = 0; row < BoardRows.Length; row++)
            {
                var panels = ParseRow(BoardRows[row], true, config.Rules.EnableShockPanels, $"BoardRows[{row}]");
                for (var column = 0; column < panels.Length; column++)
                    cells[column, row] = panels[column];
            }
            var board = new BoardState(cells);
            var usedLocks = new HashSet<(int, int)>();
            foreach (var item in Locks)
            {
                if ((uint)item.Column >= PuzzleConfig.ColumnCount || (uint)item.Row >= PuzzleConfig.RowCount ||
                    !usedLocks.Add((item.Column, item.Row)))
                    throw new ArgumentException($"Invalid or duplicated lock at ({item.Column},{item.Row}).");
                board.LockInitialPanel(item.Column, item.Row, config.Rules.LockedPanelClearBatches);
            }
            foreach (var item in Garbage)
            {
                if (item.Row < 0 || item.Row > PuzzleConfig.RowCount - item.Height ||
                    !board.TryAddGarbage(new GarbageSize(item.Width, item.Height, item.Kind), item.Column, item.Row, 0))
                    throw new ArgumentException($"Invalid or overlapping {item.Kind} garbage at ({item.Column},{item.Row}), {item.Width}×{item.Height}.");
            }
            return board;
        }

        internal static PanelKind[] ParseRow(string text, bool allowEmpty, bool allowShock, string field)
        {
            if (text?.Length != PuzzleConfig.ColumnCount)
                throw new ArgumentException($"{field}: expected six panel codes.");
            var panels = new PanelKind[text.Length];
            for (var index = 0; index < text.Length; index++)
            {
                panels[index] = text[index] switch
                {
                    '.' when allowEmpty => PanelKind.Empty,
                    'C' => PanelKind.Coral,
                    'A' => PanelKind.Amber,
                    'M' => PanelKind.Mint,
                    'Z' => PanelKind.Azure,
                    'V' => PanelKind.Violet,
                    'S' when allowShock => PanelKind.Shock,
                    _ => throw new ArgumentException($"{field}: unsupported panel '{text[index]}' at column {index + 1}.")
                };
            }
            return panels;
        }

        public static char PanelCode(PanelKind kind) => kind switch
        {
            PanelKind.Empty => '.', PanelKind.Coral => 'C', PanelKind.Amber => 'A',
            PanelKind.Mint => 'M', PanelKind.Azure => 'Z', PanelKind.Violet => 'V',
            PanelKind.Shock => 'S', _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    [Serializable]
    public struct ScenarioLock
    {
        public int Column;
        public int Row;
    }

    [Serializable]
    public struct ScenarioGarbage
    {
        public int Column;
        public int Row;
        public int Width;
        public int Height;
        public GarbageKind Kind;
    }

    [Serializable]
    public struct ScheduledVolley
    {
        public double AtSeconds;
        public double WarningSeconds;
        public AttackSource Source;
        public int Count;
        public int Width;
        public int Height;
        public GarbageKind Kind;
    }
}
