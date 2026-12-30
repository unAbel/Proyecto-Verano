namespace ChainFall.Features.Puzzle.Domain
{
    public interface IPuzzleReadView
    {
        PuzzleStatus Status { get; }
        long Tick { get; }
        long Score { get; }
        double RiseFraction { get; }
        bool IsInDanger { get; }
        bool IsNearTop { get; }
        double DangerSecondsRemaining { get; }
        double DangerFraction { get; }
        bool IsGraceProtected { get; }
        int BestChain { get; }
        int ConvertedLayers { get; }
        double StopFraction { get; }
        double RiseSpeedRowsPerSecond { get; }
        long InsertedRows { get; }
        int GarbageCount { get; }
        int PendingAttackCount { get; }
        int PendingAttackPower { get; }
        AttackWaitReason NextAttackWaitReason { get; }
        double SurvivalPressureCharge { get; }
        PressureMode ActivePressureMode { get; }

        bool CanSwap(BoardPosition from, BoardPosition to);
        PanelSnapshot ReadPanel(int column, int row);
        PanelKind ReadPreview(int column);
        int ReadColumnTop(int column);
        GarbageSnapshot ReadGarbage(int index);
        PendingAttack ReadPendingAttack(int index);
    }
}
