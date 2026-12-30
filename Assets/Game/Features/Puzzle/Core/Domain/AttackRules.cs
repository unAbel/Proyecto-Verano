using System;
using System.Collections.Generic;
using static ChainFall.Features.Puzzle.Domain.PuzzleConfig;

namespace ChainFall.Features.Puzzle.Domain
{
    public readonly struct GarbageSize
    {
        public GarbageSize(int width, int height, GarbageKind kind = GarbageKind.Normal)
        {
            Width = width;
            Height = height;
            Kind = kind;
        }

        public int Width { get; }
        public int Height { get; }

        public GarbageKind Kind { get; }
        public int Area => Width * Height;
        public bool IsValid => Width >= 1 && Width <= ColumnCount && Height >= 1 && Height <= RowCount &&
            Kind is GarbageKind.Normal or GarbageKind.Metal or GarbageKind.Chained;
    }

    public enum IncomingAttackOrigin { Scenario, SurvivalPressure, Participant }
    public enum AttackWaitReason { None, Warning, LandingGap, Danger, Resolving, Swap, OccupiedEntry }

    public readonly struct PendingAttack
    {
        public PendingAttack(GarbageSize size, long readyTick, int column, AttackSource source = AttackSource.Scheduled,
            int panelCount = 0, int chainDepth = 0, IncomingAttackOrigin origin = IncomingAttackOrigin.Scenario)
        {
            Size = size;
            ReadyTick = readyTick;
            Column = column;
            Source = source;
            PanelCount = panelCount;
            ChainDepth = chainDepth;
            Origin = origin;
        }

        public GarbageSize Size { get; }
        public long ReadyTick { get; }
        public int Column { get; }
        public AttackSource Source { get; }
        public IncomingAttackOrigin Origin { get; }
        public int PanelCount { get; }
        public int ChainDepth { get; }

        internal PendingAttack WithSize(GarbageSize size, int column) =>
            new(size, ReadyTick, column, Source, PanelCount, ChainDepth, Origin);
    }

    internal readonly struct AttackPart
    {
        internal AttackPart(GarbageSize size, AttackSource source, int count)
        {
            Size = size;
            Source = source;
            Count = count;
        }

        internal GarbageSize Size { get; }
        internal AttackSource Source { get; }
        internal int Count { get; }
    }

    internal static class AttackRules
    {
        internal const int MinimumComboPanels = 4;
        internal const int MinimumChainDepth = 2;

        private static readonly int[][] ComboWidths =
        {
            new[] { 3 }, new[] { 4 }, new[] { 5 }, new[] { 6 }, new[] { 3, 4 },
            new[] { 4, 4 }, new[] { 5, 5 }, new[] { 5, 6 }, new[] { 6, 6 },
            new[] { 6, 6, 6 }, new[] { 6, 6, 6, 6 },
            new[] { 6, 6, 6, 6, 6, 6 }, new[] { 6, 6, 6, 6, 6, 6, 6, 6 }
        };

        public static void AddAttack(AttackSource source, int count, PuzzleExperimentRules rules, List<GarbageSize> output)
        {
            if (source == AttackSource.Chain && rules.EnableChainAttacks)
                AddChain(count, output, rules.EnableChainedGarbage && count >= rules.ChainedGarbageMinimumChainDepth
                    ? GarbageKind.Chained : GarbageKind.Normal);
            else if (source == AttackSource.Combo && rules.EnableComboAttacks)
                AddCombo(count, output);
            else if (source == AttackSource.Shock && rules.EnableShockPanels && rules.EnableMetalGarbage)
                for (var index = 3; index <= count; index++)
                    output.Add(new GarbageSize(ColumnCount, 1, GarbageKind.Metal));
        }

        internal static void SplitRemainder(GarbageSize original, int remaining, out GarbageSize primary, out GarbageSize tail)
        {
            var rows = remaining / original.Width;
            var cells = remaining % original.Width;
            primary = rows > 0 ? new GarbageSize(original.Width, rows, original.Kind) :
                new GarbageSize(cells, 1, original.Kind);
            tail = rows > 0 && cells > 0 ? new GarbageSize(cells, 1, original.Kind) : default;
        }

        public static void AddCombo(int count, List<GarbageSize> output)
        {
            if (count < MinimumComboPanels)
                return;
            var index = count >= 27 ? 12 : count >= 20 ? 11 : Math.Min(count - MinimumComboPanels, 10);
            foreach (var width in ComboWidths[index])
                output.Add(new GarbageSize(width, 1));
        }

        public static void AddChain(int depth, List<GarbageSize> output, GarbageKind kind = GarbageKind.Normal)
        {
            for (var rows = depth - 1; rows > 0; rows -= RowCount)
                output.Add(new GarbageSize(ColumnCount, Math.Min(rows, RowCount), kind));
        }
    }
}
