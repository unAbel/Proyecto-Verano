using System.IO;
using System;
using static ChainFall.Features.Puzzle.Domain.PuzzleConfig;

namespace ChainFall.Features.Puzzle.Domain
{
    internal sealed class PanelRowGenerator
    {
        private const int OpeningPatternColumns = 4;
        private MatchRandom _random;
        private MatchRandom _shockRandom;
        private MatchRandom _conversionRandom;
        private readonly int _shockPanelPercent;

        public PanelRowGenerator(int seed, int shockPanelPercent = 0)
        {
            _random = new MatchRandom(seed, stream: 1);
            _shockRandom = new MatchRandom(seed, stream: 3);
            _conversionRandom = new MatchRandom(seed, stream: 67);
            _shockPanelPercent = shockPanelPercent;
        }

        internal PanelRowGenerator Copy()
        {
            var copy = (PanelRowGenerator)MemberwiseClone();
            copy._random = _random.Copy();
            copy._shockRandom = _shockRandom.Copy();
            copy._conversionRandom = _conversionRandom.Copy();
            return copy;
        }

        public BoardState CreateBoard(int initialRows, bool competitive = false)
        {
            var initial = new PanelKind[ColumnCount, RowCount];
            var first = Choose(PanelKind.Empty, PanelKind.Empty);
            var second = Choose(first, PanelKind.Empty);
            var start = competitive ? _random.Next(ColumnCount - OpeningPatternColumns + 1) : 0;
            var reversed = competitive && _random.Next(2) == 1;
            for (var column = 0; column < start; column++)
                initial[column, 0] = Choose(first, PanelKind.Empty);
            initial[start, 0] = first;
            initial[start + 1, 0] = reversed ? second : first;
            initial[start + 2, 0] = reversed ? first : second;
            initial[start + 3, 0] = first;

            for (var row = 0; row < initialRows; row++)
            for (var column = row == 0 ? start + OpeningPatternColumns : 0; column < ColumnCount; column++)
            {
                var horizontal = column >= 2 && initial[column - 1, row] == initial[column - 2, row]
                    ? initial[column - 1, row] : PanelKind.Empty;
                var vertical = row >= 2 && initial[column, row - 1] == initial[column, row - 2]
                    ? initial[column, row - 1] : PanelKind.Empty;
                initial[column, row] = ChooseGeneratedPanel(horizontal, vertical);
            }

            return new BoardState(initial);
        }

        public PanelKind[] CreatePreview(BoardState board)
        {
            var nextRow = new PanelKind[ColumnCount];
            for (var column = 0; column < ColumnCount; column++)
            {
                var horizontal = column >= 2 && nextRow[column - 1] == nextRow[column - 2]
                    ? nextRow[column - 1] : PanelKind.Empty;
                var bottom = board.GetKind(column, 0);
                var vertical = bottom == board.GetKind(column, 1) ? bottom : PanelKind.Empty;
                nextRow[column] = ChooseGeneratedPanel(horizontal, vertical);
            }
            return nextRow;
        }

        private PanelKind ChooseGeneratedPanel(PanelKind horizontal, PanelKind vertical)
        {
            if (_shockPanelPercent > 0 && horizontal != PanelKind.Shock && vertical != PanelKind.Shock &&
                _shockRandom.Next(100) < _shockPanelPercent)
                return PanelKind.Shock;
            return Choose(horizontal, vertical);
        }

        public PanelKind ChooseConversion() => PanelKinds.FromPlayableIndex(_conversionRandom.Next(PanelKinds.PlayableCount));

        private PanelKind Choose(PanelKind firstExcluded, PanelKind secondExcluded)
        {
            var available = PanelKinds.PlayableCount;
            for (var index = 0; index < PanelKinds.PlayableCount; index++)
            {
                var kind = PanelKinds.FromPlayableIndex(index);
                if (kind == firstExcluded || kind == secondExcluded)
                    available--;
            }
            var selection = _random.Next(available);
            for (var index = 0; index < PanelKinds.PlayableCount; index++)
            {
                var candidate = PanelKinds.FromPlayableIndex(index);
                if (candidate != firstExcluded && candidate != secondExcluded && selection-- == 0)
                    return candidate;
            }
            throw new InvalidOperationException("No available panel kind.");
        }

        internal void WriteState(BinaryWriter writer)
        {
            writer.Write(_random.State);
            writer.Write(_shockRandom.State);
            writer.Write(_conversionRandom.State);
        }
    }
}
