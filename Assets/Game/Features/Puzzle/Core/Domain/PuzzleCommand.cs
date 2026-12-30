namespace ChainFall.Features.Puzzle.Domain
{
    public enum ParticipantSlot { First = 1, Second = 2 }

    public readonly struct PuzzleCommand
    {
        public const int MaxRaiseBufferTicks = 12;

        internal enum ActionKind { None, Swap, Raise }
        internal ActionKind Action { get; }
        internal BoardPosition From { get; }
        internal BoardPosition To { get; }
        internal int RaiseBufferTicks { get; }

        private PuzzleCommand(ActionKind action, BoardPosition from, BoardPosition to, int bufferTicks)
        {
            Action = action;
            From = from;
            To = to;
            RaiseBufferTicks = bufferTicks;
        }

        public byte Encode()
        {
            if (Action == ActionKind.Raise && (uint)RaiseBufferTicks <= MaxRaiseBufferTicks)
                return (byte)(120 + RaiseBufferTicks);
            if (Action != ActionKind.Swap || (uint)From.ColumnIndex >= 6 || (uint)To.ColumnIndex >= 6 ||
                (uint)From.RowIndex >= 12 || From.RowIndex != To.RowIndex ||
                System.Math.Abs(From.ColumnIndex - To.ColumnIndex) != 1)
                throw new System.InvalidOperationException("Invalid command.");
            return (byte)(From.RowIndex * 10 + System.Math.Min(From.ColumnIndex, To.ColumnIndex) * 2 +
                (From.ColumnIndex > To.ColumnIndex ? 1 : 0));
        }

        public static bool TryDecode(byte value, out PuzzleCommand command)
        {
            command = default;
            if (value > 120 + MaxRaiseBufferTicks)
                return false;
            var left = value % 10 / 2;
            command = value >= 120 ? Raise(value - 120) :
                Swap(new BoardPosition(left + value % 2, value / 10), new BoardPosition(left + 1 - value % 2, value / 10));
            return true;
        }

        public static PuzzleCommand Swap(BoardPosition from, BoardPosition to) => new(ActionKind.Swap, from, to, 0);
        public static PuzzleCommand Raise(int bufferTicks = 0) => new(ActionKind.Raise, default, default, bufferTicks);
    }
}
