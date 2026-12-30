using System;

namespace ChainFall.Features.Puzzle.Domain
{
    public enum PanelKind { Empty = 0, Coral = 1, Amber = 2, Mint = 3, Azure = 4, Violet = 5, Shock = 6 }

    public static class PanelKinds
    {
        public const int PlayableCount = 5;
        internal const int BitsPerRevealedPanel = 3;
        internal const int RevealedPanelMask = (1 << BitsPerRevealedPanel) - 1;

        public static int PlayableIndex(PanelKind kind)
        {
            var index = (int)kind - (int)PanelKind.Coral;
            if ((uint)index >= PlayableCount)
                throw new ArgumentOutOfRangeException(nameof(kind));
            return index;
        }

        public static PanelKind FromPlayableIndex(int index)
        {
            if ((uint)index >= PlayableCount)
                throw new ArgumentOutOfRangeException(nameof(index));
            return (PanelKind)((int)PanelKind.Coral + index);
        }

        internal static PanelKind ReadRevealedKind(int encodedColors, int columnOffset) =>
            (PanelKind)((encodedColors >> (BitsPerRevealedPanel * columnOffset)) & RevealedPanelMask);
    }
    public enum PanelPhase { Stable, Swapping, Hovering, Falling, Clearing, Popped }
    public enum GarbagePhase { Resting, Falling, Converting }
    public enum PuzzleStatus { Playing, Paused, GameOver }
    public enum AttackSource { Combo, Chain, Shock, Scheduled }
    public enum GarbageKind { Normal, Metal, Chained }
    public enum PuzzleEventKind
    {
        Swap, Land, ClearStarted, Pop, Combo, Chain, Stop, RaiseAccepted, RaiseBlocked, IncomingAttack,
        AttackPrepared, RivalDelayed, GarbageEntered, GarbageImpact, GarbageConverting, GarbageConverted, Danger, Defeat, AttackConfirmed, AttackTransferred, AttackCancelled, GarbageUnlocked, PanelUnlocked, ClearCommitted, AttackExcess
    }

    public readonly struct BoardPosition
    {
        public BoardPosition(int columnIndex, int rowIndex)
        {
            ColumnIndex = columnIndex;
            RowIndex = rowIndex;
        }

        public int ColumnIndex { get; }
        public int RowIndex { get; }

        public void Deconstruct(out int column, out int row)
        {
            column = ColumnIndex;
            row = RowIndex;
        }
    }

    public readonly struct PanelSnapshot
    {
        public PanelSnapshot(PanelKind kind, int id, PanelPhase phase, long startTick, long endTick, BoardPosition from,
            long releaseTick, bool isGarbage = false, bool carriesChain = false, long insertionTick = 0, int lockedClearBatches = 0)
        {
            Kind = kind;
            Id = id;
            Phase = phase;
            StartTick = startTick;
            EndTick = endTick;
            From = from;
            ReleaseTick = releaseTick;
            IsGarbage = isGarbage;
            CarriesChain = carriesChain;
            InsertionTick = insertionTick;
            LockedClearBatches = lockedClearBatches;
        }

        public PanelKind Kind { get; }
        public int Id { get; }
        public PanelPhase Phase { get; }
        public long StartTick { get; }
        public long EndTick { get; }
        public BoardPosition From { get; }
        public long ReleaseTick { get; }
        public bool IsGarbage { get; }
        public bool CarriesChain { get; }
        public long InsertionTick { get; }
        public int LockedClearBatches { get; }

        public bool IsClearing => Phase is PanelPhase.Clearing or PanelPhase.Popped;
        public bool IsFalling => Phase == PanelPhase.Falling;
    }

    public readonly struct GarbageSnapshot
    {
        public GarbageSnapshot(int id, BoardPosition position, GarbageSize size, GarbagePhase phase, long startTick, long endTick, int fromRow, int revealColors = 0, long revealTick = 0)
        {
            Id = id;
            Position = position;
            Size = size;
            Phase = phase;
            StartTick = startTick;
            EndTick = endTick;
            FromRow = fromRow;
            RevealTick = revealTick;
            _revealColors = revealColors;
        }

        public int Id { get; }
        public BoardPosition Position { get; }
        public GarbageSize Size { get; }
        public GarbagePhase Phase { get; }
        public long StartTick { get; }
        public long EndTick { get; }
        public int FromRow { get; }
        public long RevealTick { get; }
        private readonly int _revealColors;

        public PanelKind ReadRevealedPanel(int columnOffset) =>
            columnOffset >= 0 && columnOffset < Size.Width
                ? PanelKinds.ReadRevealedKind(_revealColors, columnOffset) : PanelKind.Empty;
    }

    public readonly struct PuzzleEvent
    {
        public PuzzleEvent(PuzzleEventKind kind, long tick, BoardPosition position, PanelKind panel = PanelKind.Empty,
            GarbageSize size = default, int entityId = 0, AttackSource source = AttackSource.Combo,
            int panelCount = 0, int chainDepth = 0, int durationTicks = 0, bool isIncomingDelivery = false, int power = 0)
        {
            Kind = kind;
            Tick = tick;
            Position = position;
            Panel = panel;
            PanelCount = panelCount;
            ChainDepth = chainDepth;
            DurationTicks = durationTicks;
            IsIncomingDelivery = isIncomingDelivery;
            Power = power;
            EntityId = entityId;
            Source = source;
            Size = size;
        }

        public PuzzleEventKind Kind { get; }
        public int EntityId { get; }
        public AttackSource Source { get; }
        public long Tick { get; }
        public BoardPosition Position { get; }
        public PanelKind Panel { get; }
        public int PanelCount { get; }
        public int ChainDepth { get; }
        public int DurationTicks { get; }
        public bool IsIncomingDelivery { get; }
        public int Power { get; }
        public GarbageSize Size { get; }
    }

    public sealed class BoardSnapshot
    {
        private readonly PanelSnapshot[,] _panels;
        private readonly PanelKind[] _preview;

        internal BoardSnapshot(PanelSnapshot[,] panels, PanelKind[] preview, long insertedRows)
        {
            _panels = panels;
            _preview = (PanelKind[])preview.Clone();
            InsertedRows = insertedRows;
        }

        public long InsertedRows { get; }
        public PanelSnapshot GetPanel(int columnIndex, int rowIndex) => _panels[columnIndex, rowIndex];
        public PanelKind GetPreview(int columnIndex) => _preview[columnIndex];
    }

    public readonly struct RunResult
    {
        public RunResult(Guid runId, long score)
        {
            RunId = runId;
            Score = score;
        }

        public Guid RunId { get; }
        public long Score { get; }
    }

    public readonly struct ClearFeedback
    {
        public ClearFeedback(long tick, int panelCount, int chainDepth)
        {
            Tick = tick;
            PanelCount = panelCount;
            ChainDepth = chainDepth;
        }

        public long Tick { get; }
        public int PanelCount { get; }
        public int ChainDepth { get; }
    }
}
