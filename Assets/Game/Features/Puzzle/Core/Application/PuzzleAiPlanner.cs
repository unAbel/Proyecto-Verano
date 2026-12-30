using System;
using System.Collections.Generic;
using System.Threading;
using ChainFall.Features.Puzzle.Domain;
using static ChainFall.Features.Puzzle.Domain.PuzzleConfig;

namespace ChainFall.Features.Puzzle.Application
{
    public enum AiDifficulty { Easy, Normal, Insane }

    [Serializable]
    public sealed class AiSearchSettings
    {
        public int ReactionTicks;
        public int Depth;
        public int Width;
        public int MaxNodes;
        public int DecisionNoise;

        public static AiSearchSettings For(AiDifficulty difficulty) => difficulty switch
        {
            AiDifficulty.Easy => new() { ReactionTicks = 42, Depth = 1, Width = 1, MaxNodes = 40, DecisionNoise = 420 },
            AiDifficulty.Normal => new() { ReactionTicks = 21, Depth = 3, Width = 4, MaxNodes = 180 },
            AiDifficulty.Insane => new() { ReactionTicks = 9, Depth = 6, Width = 7, MaxNodes = 600 },
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty))
        };

        public AiSearchSettings ValidatedCopy()
        {
            if (ReactionTicks is < 1 or > 600 || Depth is < 1 or > 10 || Width is < 1 or > 32 ||
                MaxNodes is < 1 or > 2000 || DecisionNoise is < 0 or > 10000)
                throw new ArgumentException("Invalid AI search budget.");
            return (AiSearchSettings)MemberwiseClone();
        }
    }

    // Solo datos visibles. El worker nunca retiene una referencia a la partida.
    public sealed class PuzzleAiPlanner
    {
        private readonly PanelKind[,] _cells = new PanelKind[ColumnCount, RowCount];
        private readonly bool[,] _blocked = new bool[ColumnCount, RowCount];
        private readonly bool[,] _garbage = new bool[ColumnCount, RowCount];
        private readonly bool[,] _legal = new bool[ColumnCount - 1, RowCount];
        private readonly int _height;
        private readonly bool _pressure;
        private readonly AiDifficulty _difficulty;
        private readonly MatchRandom _choices;
        private readonly MatchScanner _scanner = new();
        private readonly AiSearchSettings _settings;

        public PuzzleAiPlanner(IPuzzleReadView view, AiDifficulty difficulty, int seed, AiSearchSettings settings = null)
        {
            _difficulty = difficulty;
            _settings = (settings ?? AiSearchSettings.For(difficulty)).ValidatedCopy();
            _choices = new MatchRandom(unchecked(seed + (int)view.Tick), 9);
            _pressure = view.PendingAttackPower > 0 || view.IsNearTop;
            for (var row = 0; row < RowCount; row++)
            for (var column = 0; column < ColumnCount; column++)
            {
                var panel = view.ReadPanel(column, row);
                _cells[column, row] = panel.Kind;
                _garbage[column, row] = panel.IsGarbage;
                _blocked[column, row] = panel.IsGarbage || panel.LockedClearBatches > 0 || panel.Phase != PanelPhase.Stable;
                if (panel.Kind != PanelKind.Empty || panel.IsGarbage)
                    _height = row + 1;
                if (column < ColumnCount - 1)
                    _legal[column, row] = view.CanSwap(new BoardPosition(column, row), new BoardPosition(column + 1, row));
            }
        }

        private sealed class Candidate
        {
            public PanelKind[,] Cells;
            public PuzzleCommand First;
            public int Value;
        }

        public PuzzleCommand Decide(CancellationToken cancellation = default)
        {
            var depth = _settings.Depth;
            var width = _settings.Width;
            var budget = _settings.MaxNodes;
            if (!_pressure && _height < (int)_difficulty + 3)
                return PuzzleCommand.Raise();

            var frontier = new List<Candidate> { new() { Cells = _cells } };
            var next = new List<Candidate>(width);
            var matches = new List<BoardPosition>(72);
            var best = int.MinValue;
            var choice = default(PuzzleCommand);
            for (var step = 0; step < depth && budget > 0; step++)
            {
                foreach (var plan in frontier)
                {
                    cancellation.ThrowIfCancellationRequested();
                    for (var row = _height - 1; row >= 0 && budget > 0; row--)
                    for (var column = 0; column < ColumnCount - 1 && budget > 0; column++)
                    {
                        if ((step == 0 && !_legal[column, row]) || _blocked[column, row] || _blocked[column + 1, row] ||
                            plan.Cells[column, row] == plan.Cells[column + 1, row])
                            continue;
                        budget--;
                        var cells = _scanner.Eligible;
                        Array.Copy(plan.Cells, cells, cells.Length);
                        (cells[column, row], cells[column + 1, row]) = (cells[column + 1, row], cells[column, row]);
                        var first = step == 0 ? PuzzleCommand.Swap(new BoardPosition(column, row),
                            new BoardPosition(column + 1, row)) : plan.First;
                        var score = Evaluate(cells, matches, out var cleared) - step * (_pressure ? 65 : 20);
                        if (_settings.DecisionNoise > 0)
                            score += _choices.Next(_settings.DecisionNoise);
                        if (score > best)
                        {
                            best = score;
                            choice = first;
                        }
                        if (cleared || step + 1 == depth)
                            continue;
                        var index = 0;
                        while (index < next.Count && next[index].Value >= score)
                            index++;
                        if (index >= width)
                            continue;
                        // Un candidato desplazado ya no pertenece a la frontera de lectura.
                        var candidate = next.Count == width ? next[width - 1] :
                            new Candidate { Cells = new PanelKind[ColumnCount, RowCount] };
                        if (next.Count == width) next.RemoveAt(width - 1);
                        Array.Copy(cells, candidate.Cells, cells.Length);
                        candidate.First = first;
                        candidate.Value = score;
                        next.Insert(index, candidate);
                    }
                }
                (frontier, next) = (next, frontier);
                next.Clear();
            }
            return best == int.MinValue && !_pressure ? PuzzleCommand.Raise() : choice;
        }

        // Estimación conservadora. No se generan filas ni se predicen colores de conversión.
        private int Evaluate(PanelKind[,] cells, List<BoardPosition> matches, out bool cleared)
        {
            var score = 0;
            for (var column = 0; column < ColumnCount; column++)
            for (var row = 0; row < _height; row++)
            {
                if (_blocked[column, row])
                {
                    cells[column, row] = PanelKind.Empty;
                    continue;
                }
                var kind = cells[column, row];
                if (kind == PanelKind.Empty)
                    continue;
                if (row > 0 && cells[column, row - 1] == kind) score += 5;
                if (column > 0 && cells[column - 1, row] == kind) score += 3;
            }
            cleared = false;
            for (var chain = 1; chain <= 1 + (int)_difficulty; chain++)
            {
                var count = _scanner.Scan(cells, matches);
                if (count == 0)
                    break;
                cleared = true;
                score += count * 90 + (count - 3) * 80 + (chain - 1) * 300;
                foreach (var position in matches)
                {
                    var (column, row) = position;
                    cells[column, row] = PanelKind.Empty;
                    score += row * (_pressure ? 15 : 2);
                    if ((row + 1 < RowCount && _garbage[column, row + 1]) ||
                        (column > 0 && _garbage[column - 1, row]) ||
                        (column + 1 < ColumnCount && _garbage[column + 1, row]))
                        score += 240;
                }
                for (var column = 0; column < ColumnCount; column++)
                {
                    var target = 0;
                    for (var row = 0; row < _height; row++)
                    {
                        if (_blocked[column, row])
                            target = row + 1;
                        else if (cells[column, row] != PanelKind.Empty)
                        {
                            var kind = cells[column, row];
                            cells[column, row] = PanelKind.Empty;
                            cells[column, target++] = kind;
                        }
                    }
                }
            }
            return score;
        }
    }
}
