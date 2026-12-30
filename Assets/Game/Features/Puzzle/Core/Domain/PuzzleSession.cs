using System.IO;
using System;
using System.Collections.Generic;
using static ChainFall.Features.Puzzle.Domain.PuzzleConfig;

namespace ChainFall.Features.Puzzle.Domain
{
    internal sealed class PuzzleSession : IPuzzleReadView
    {
        private readonly struct ClearBatch
        {
            public ClearBatch(long endTick, int count, int depth, bool wasNearTop, BoardPosition anchor)
            {
                EndTick = endTick;
                Count = count;
                Depth = depth;
                WasNearTop = wasNearTop;
                Anchor = anchor;
            }

            public long EndTick { get; }
            public int Count { get; }
            public int Depth { get; }
            public bool WasNearTop { get; }
            public BoardPosition Anchor { get; }
        }

        private readonly struct ChainCombo
        {
            public ChainCombo(long sequence, int count, BoardPosition anchor, AttackSource source = AttackSource.Combo)
            {
                Sequence = sequence;
                Count = count;
                Anchor = anchor;
                Source = source;
            }

            public AttackSource Source { get; }
            public BoardPosition Anchor { get; }
            public long Sequence { get; }
            public int Count { get; }
        }

        private sealed class ActiveChain
        {
            public ActiveChain(int id) => Id = id;
            public int Id { get; }
            public int Depth { get; set; }
            public BoardPosition Anchor { get; set; }
            public List<ChainCombo> Combos { get; } = new();
        }

        private BoardState _board;
        private PanelRowGenerator _generator;
        private SurvivalPressure _pressure;
        private readonly GarbageDeliverySettings _delivery;
        private List<AttackPart> _outgoingGarbage = new();
        private List<AttackPart> _confirmedParts = new();
        private readonly bool _isVersus;
        private List<ClearBatch> _pendingClears = new();
        private List<ActiveChain> _activeChains = new();
        private List<BoardPosition> _matchedCells = new(ColumnCount * RowCount);
        private List<PendingAttack> _pendingGarbage = new();
        private List<GarbageSize> _attackShapes = new();
        private List<PuzzleEvent> _events = new(128);
        private PanelKind[] _preview;
        private PanelKind[][] _authoredRows = Array.Empty<PanelKind[]>();
        private (int Tick, int Warning, AttackSource Source, int Count, GarbageSize[] Sizes)[] _scheduledVolleys =
            Array.Empty<(int, int, AttackSource, int, GarbageSize[])>();
        private int _nextAuthoredRow;
        private int _nextScheduledVolley;
        private int _nextChainId;
        private long _nextAttackSequence;
        private int _nextGarbageColumnOffset;
        private int _dangerTicksRemaining;
        private int _stopTicksRemaining;
        private bool _raiseRequested;
        private bool _wasNearTop;
        private long _earliestDeliveryTick;
        private long _bufferedRaiseUntil = -1;
        private long _chargeStartTick;
        private int _receivedVolleys;

        internal PuzzleSession CopyWithoutEvents()
        {
            // Filas y oleadas de escenario son inmutables después de componer la sesión.
            var copy = (PuzzleSession)MemberwiseClone();
            copy._board = _board.Copy();
            copy._generator = _generator.Copy();
            copy._pressure = _pressure?.Copy();
            copy._preview = (PanelKind[])_preview.Clone();
            copy._outgoingGarbage = new List<AttackPart>(_outgoingGarbage);
            copy._confirmedParts = new List<AttackPart>();
            copy._pendingClears = new List<ClearBatch>(_pendingClears);
            copy._pendingGarbage = new List<PendingAttack>(_pendingGarbage);
            copy._activeChains = _activeChains.ConvertAll(chain =>
            {
                var result = new ActiveChain(chain.Id) { Depth = chain.Depth, Anchor = chain.Anchor };
                result.Combos.AddRange(chain.Combos);
                return result;
            });
            copy._matchedCells = new List<BoardPosition>();
            copy._attackShapes = new List<GarbageSize>();
            copy._events = new List<PuzzleEvent>();
            return copy;
        }

        public PuzzleSession(PuzzleConfig config, int seed) : this(config, seed, null) { }

        internal PuzzleSession(PuzzleConfig config, int seed, BoardState initialBoard, GarbageDeliverySettings versusDelivery = null,
            ScenarioSetup scenario = null, GarbageDeliverySettings survivalDelivery = null, bool scheduleScenarioVolleys = false)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            _initialSpeed = SpeedUnits(config.RiseRowsPerSecond);
            _speedStep = SpeedUnits(config.RiseStepRowsPerSecond);
            _maximumSpeed = SpeedUnits(config.MaxRiseRowsPerSecond);
            _manualSpeed = SpeedUnits(config.RaiseRowsPerSecond);
            _generator = new PanelRowGenerator(seed, config.Rules.EnableShockPanels ? config.Rules.ShockPanelPercent : 0);
            _board = initialBoard ?? scenario?.CreateBoard(config) ?? _generator.CreateBoard(config.InitialRows, versusDelivery != null);
            if (scenario != null)
                ConfigureScenario(scenario, scheduleScenarioVolleys);
            _preview = !string.IsNullOrEmpty(scenario?.Preview)
                ? ScenarioSetup.ParseRow(scenario.Preview, false, config.Rules.EnableShockPanels, nameof(scenario.Preview))
                : GetNextPreview();
            _dangerTicksRemaining = config.GraceTicks;
            _isVersus = versusDelivery != null;
            _delivery = versusDelivery ?? survivalDelivery ?? config.Pressure?.Delivery;
            if (versusDelivery == null && config.Pressure != null)
                _pressure = new SurvivalPressure(config.Pressure, config.Pressure.PressureSeed ?? seed, config.Rules);
            ActivePressureMode = scheduleScenarioVolleys ? PressureMode.Scheduled :
                _pressure != null ? PressureMode.Automatic : PressureMode.Off;
        }

        public PuzzleConfig Config { get; }
        public Guid RunId { get; } = Guid.NewGuid();
        public PuzzleStatus Status { get; private set; } = PuzzleStatus.Playing;
        public long Tick { get; private set; }
        public long Score { get; private set; }
        private const long SpeedScale = 1000000;
        private const long RowUnits = SpeedScale * TicksPerSecond;
        private long _riseUnits;
        private readonly long _initialSpeed, _speedStep, _maximumSpeed, _manualSpeed;
        private static long SpeedUnits(double speed) => checked((long)Math.Round(speed * SpeedScale, MidpointRounding.AwayFromZero));
        public double RiseFraction => _riseUnits / (double)RowUnits;
        public bool IsInDanger => _board.IsTopOccupied;
        public bool IsNearTop => _board.IsNearTop;
        public double DangerSecondsRemaining => IsInDanger ? _dangerTicksRemaining / (double)TicksPerSecond : 0;
        public double DangerFraction => IsInDanger ? _dangerTicksRemaining / (double)Config.GraceTicks : 0;
        public bool IsGraceProtected => IsInDanger && (_stopTicksRemaining > 0 || _board.HasTopOutProtection);
        public int BestChain { get; private set; }
        public int ConvertedLayers { get; private set; }
        public double StopFraction => Config.MaxStopSeconds > 0 ? StopSecondsRemaining / Config.MaxStopSeconds : 0;
        public double StopSecondsRemaining => _stopTicksRemaining / (double)TicksPerSecond;
        private long AutomaticSpeed => Math.Min(_maximumSpeed,
            _initialSpeed + (Config.Rules.EnableProgressiveRiseSpeed ? Tick / Config.RiseStepTicks * _speedStep : 0));
        public double RiseSpeedRowsPerSecond => AutomaticSpeed / (double)SpeedScale;
        public ClearFeedback? LastClear { get; private set; }
        public RunResult? Result { get; private set; }
        public long InsertedRows => _board.InsertedRows;
        public int GarbageCount => _board.GarbageCount;
        public int PendingAttackCount => _pendingGarbage.Count;
        public int PendingAttackPower
        {
            get
            {
                var power = 0;
                foreach (var pending in _pendingGarbage)
                    power += pending.Size.Area;
                return power;
            }
        }

        public AttackWaitReason NextAttackWaitReason
        {
            get
            {
                if (_pendingGarbage.Count == 0)
                    return AttackWaitReason.None;
                var attack = _pendingGarbage[0];
                if (Tick < attack.ReadyTick)
                    return AttackWaitReason.Warning;
                if (Tick < _earliestDeliveryTick)
                    return AttackWaitReason.LandingGap;
                if (IsInDanger)
                    return AttackWaitReason.Danger;
                if (_board.HasUnsettledBoardChanges || _activeChains.Count > 0)
                    return AttackWaitReason.Resolving;
                if (Tick < attack.ReadyTick + Config.SwapTicks && _board.HasSwapInColumns(attack.Column, attack.Size.Width))
                    return AttackWaitReason.Swap;
                return _board.CanAddGarbage(attack.Size, attack.Column, RowCount)
                    ? AttackWaitReason.None : AttackWaitReason.OccupiedEntry;
            }
        }
        public PressureMode ActivePressureMode { get; }
        public long? NextPressureVolleyTick => _pressure?.NextAttackTick;
        public double SurvivalPressureCharge => _pressure == null ? 0 : Math.Min(1,
            (Tick - _chargeStartTick) / (double)Math.Max(1, _pressure.NextAttackTick - _chargeStartTick));
        public bool CanRaise => Config.Rules.EnableManualRaise && Status == PuzzleStatus.Playing && !_raiseRequested && !IsInDanger && !_board.HasPanelOrGarbageMotion;

        public BoardSnapshot GetBoardSnapshot() => _board.GetSnapshot(_preview);
        public PanelSnapshot ReadPanel(int column, int row) => _board.ReadPanel(column, row);
        public PanelKind ReadPreview(int column) => _preview[column];
        public int ReadColumnTop(int column) => _board.GetColumnTop(column);
        public GarbageSnapshot ReadGarbage(int index) => _board.ReadGarbage(index);
        public PendingAttack ReadPendingAttack(int index) => _pendingGarbage[index];

        public void DrainEvents(List<PuzzleEvent> destination)
        {
            destination.Clear();
            destination.AddRange(_events);
            _events.Clear();
        }

        public bool CanSwap(BoardPosition from, BoardPosition to) =>
            Status == PuzzleStatus.Playing && !ExpiredInDanger && _board.CanSwap(from, to);

        public bool TrySwap(BoardPosition from, BoardPosition to)
        {
            if (Status != PuzzleStatus.Playing || ExpiredInDanger || !_board.TrySwap(from, to, Tick, Config.SwapTicks))
                return false;
            _events.Add(new PuzzleEvent(PuzzleEventKind.Swap, Tick, from));
            return true;
        }

        public bool TryRaise()
        {
            if (!CanRaise)
                return false;
            _raiseRequested = true;
            _stopTicksRemaining = 0;
            _bufferedRaiseUntil = -1;
            _events.Add(new PuzzleEvent(PuzzleEventKind.RaiseAccepted, Tick, default));
            return true;
        }

        public bool TryRequestRaise(int bufferTicks)
        {
            if (!Config.Rules.EnableManualRaise || (uint)bufferTicks > PuzzleCommand.MaxRaiseBufferTicks || Status != PuzzleStatus.Playing || IsInDanger)
                return false;
            if (TryRaise())
                return true;
            if (_raiseRequested || _board.HasUnsettledBoardChanges || bufferTicks == 0)
                return false;

            _bufferedRaiseUntil = Tick + bufferTicks;
            return true;
        }

        public void Pause()
        {
            if (Status == PuzzleStatus.Playing)
            {
                _bufferedRaiseUntil = -1;
                Status = PuzzleStatus.Paused;
            }
        }

        public void Resume()
        {
            if (Status == PuzzleStatus.Paused)
                Status = PuzzleStatus.Playing;
        }

        public void AdvanceOneTick()
        {
            if (Status != PuzzleStatus.Playing)
                return;

            Tick++;
            var wasProtected = _board.HasTopOutProtection;
            var wasResolving = _board.HasUnsettledBoardChanges;
            var wasStopped = _stopTicksRemaining > 0;
            var wasInDanger = IsInDanger;

            _board.CompletePanels(Tick, _events);
            ConvertedLayers += _board.CompleteConversions(Tick, _events);
            var hoverTicks = Math.Max(Config.MinHoverTicks, Config.HoverTicks - (int)(Tick / Config.HoverReductionIntervalTicks));
            if (_board.AdvanceGravity(Tick, hoverTicks, Config.FallTicks, _events))
                _earliestDeliveryTick = _delivery == null ? Tick : Tick + _delivery.GapTicks;
            CommitCompletedClears();
            DetectClear();
            _board.ClearSettledCauses();
            CloseChains();
            ScheduleSurvivalPressureVolley();
            ScheduleScriptedVolleys();
            TryDeliverQueuedGarbage();

            var isResolving = _board.HasUnsettledBoardChanges;
            if (wasStopped && !wasResolving && !isResolving && _stopTicksRemaining > 0)
                _stopTicksRemaining--;

            if (IsInDanger)
            {
                ExpireRaise();
                _raiseRequested = false;
                if (wasInDanger && !wasStopped && !wasProtected && !_board.HasTopOutProtection
                    && _dangerTicksRemaining > 0)
                    _dangerTicksRemaining--;
                if (ExpiredInDanger && !_board.HasPanelOrGarbageMotion)
                    EndRun();
                PublishNearTopWarning();
                return;
            }

            _dangerTicksRemaining = Config.GraceTicks;
            if (_bufferedRaiseUntil >= Tick && !isResolving)
                TryRaise();
            ExpireRaise();
            if ((wasStopped && !_raiseRequested) || wasResolving || isResolving)
            {
                PublishNearTopWarning();
                return;
            }

            if (!_raiseRequested && !Config.Rules.EnableAutomaticRise)
            {
                PublishNearTopWarning();
                return;
            }

            _riseUnits += _raiseRequested ? _manualSpeed : AutomaticSpeed;
            if (_riseUnits >= RowUnits)
            {
                _board.Insert(_preview, Tick);
                _preview = GetNextPreview();
                _riseUnits = _raiseRequested ? 0 : _riseUnits - RowUnits;
                _raiseRequested = false;
                DetectClear();
            }
            PublishNearTopWarning();
        }

        private void ExpireRaise()
        {
            if (_bufferedRaiseUntil < 0 || Tick < _bufferedRaiseUntil)
                return;
            _bufferedRaiseUntil = -1;
            _events.Add(new PuzzleEvent(PuzzleEventKind.RaiseBlocked, Tick, default));
        }

        private PanelKind[] GetNextPreview() => _nextAuthoredRow < _authoredRows.Length
            ? _authoredRows[_nextAuthoredRow++] : _generator.CreatePreview(_board);

        private void ConfigureScenario(ScenarioSetup scenario, bool scheduleVolleys)
        {
            if (scenario.GeneratedRows == null || scenario.GeneratedRows.Length > 72)
                throw new ArgumentException("GeneratedRows must contain at most 72 rows.");
            _authoredRows = new PanelKind[scenario.GeneratedRows.Length][];
            for (var index = 0; index < _authoredRows.Length; index++)
                _authoredRows[index] = ScenarioSetup.ParseRow(scenario.GeneratedRows[index], false,
                    Config.Rules.EnableShockPanels, $"GeneratedRows[{index}]");

            if (!scheduleVolleys)
                return;
            if (scenario.Volleys == null || scenario.Volleys.Length > 72)
                throw new ArgumentException("Volleys must contain at most 72 entries.");
            _scheduledVolleys = new (int, int, AttackSource, int, GarbageSize[])[scenario.Volleys.Length];
            var previousTick = 0;
            for (var index = 0; index < scenario.Volleys.Length; index++)
            {
                var volley = scenario.Volleys[index];
                var at = PuzzleConfig.RequirePositiveTimingTicks(volley.AtSeconds, $"Volleys[{index}].AtSeconds");
                var warning = volley.WarningSeconds == 0 ? 0 :
                    PuzzleConfig.RequirePositiveTimingTicks(volley.WarningSeconds, $"Volleys[{index}].WarningSeconds");
                if (at < previousTick)
                    throw new ArgumentException($"Volleys[{index}]: sort by ascending announcement time.");
                previousTick = at;
                _attackShapes.Clear();
                if (volley.Source == AttackSource.Scheduled)
                {
                    var size = new GarbageSize(volley.Width, volley.Height, volley.Kind);
                    if (!size.IsValid)
                        throw new ArgumentException($"Volleys[{index}]: invalid garbage dimensions or type.");
                    _attackShapes.Add(size);
                }
                else
                {
                    if (volley.Count < 2 || volley.Count > ColumnCount * RowCount)
                        throw new ArgumentException($"Volleys[{index}]: invalid attack count.");
                    AttackRules.AddAttack(volley.Source, volley.Count, Config.Rules, _attackShapes);
                    if (_attackShapes.Count == 0)
                        throw new ArgumentException($"Volleys[{index}]: attack source disabled or invalid for this count.");
                }
                _scheduledVolleys[index] = (at, warning, volley.Source, volley.Count, _attackShapes.ToArray());
            }
            _attackShapes.Clear();
        }

        private void ScheduleScriptedVolleys()
        {
            while (_nextScheduledVolley < _scheduledVolleys.Length && _scheduledVolleys[_nextScheduledVolley].Tick == Tick)
            {
                var volley = _scheduledVolleys[_nextScheduledVolley++];
                foreach (var size in volley.Sizes)
                    QueueVolleyPart(size, volley.Warning, volley.Source, volley.Count);
            }
        }

        private void PublishNearTopWarning()
        {
            var near = IsNearTop;
            if (near && !_wasNearTop)
                _events.Add(new PuzzleEvent(PuzzleEventKind.Danger, Tick, new BoardPosition(0, RowCount - 1)));
            _wasNearTop = near;
        }

        internal void EnqueueAttack(GarbageSize size, int column, long readyTick, AttackSource source = AttackSource.Scheduled, int count = 0,
            IncomingAttackOrigin origin = IncomingAttackOrigin.Scenario)
        {
            if (!size.IsValid || column < 0 || column > ColumnCount - size.Width)
                throw new ArgumentOutOfRangeException(nameof(size));
            _pendingGarbage.Add(new PendingAttack(size, readyTick, column, source,
                source is AttackSource.Combo or AttackSource.Shock ? count : 0, source == AttackSource.Chain ? count : 0, origin));
            _events.Add(new PuzzleEvent(PuzzleEventKind.IncomingAttack, Tick,
                new BoardPosition(column, RowCount), size: size, source: source,
                panelCount: source is AttackSource.Combo or AttackSource.Shock ? count : 0,
                chainDepth: source == AttackSource.Chain ? count : 0, power: size.Area));
        }

        private bool ExpiredInDanger => IsInDanger && _dangerTicksRemaining == 0;

        private void DetectClear()
        {
            var count = _board.ScanMatches(_matchedCells, Config.Rules.AllowLockedPanelsInMatches);
            if (count == 0)
                return;

            var chain = FindOrMergeChainForCurrentClear();
            chain.Depth++;
            var anchor = _matchedCells[0];
            chain.Anchor = anchor;
            BestChain = Math.Max(BestChain, chain.Depth);
            if (count >= 4 && Config.Rules.EnableComboAttacks)
                chain.Combos.Add(new ChainCombo(++_nextAttackSequence, count, anchor));
            var shockPanels = 0;
            if (Config.Rules.EnableShockPanels && Config.Rules.EnableMetalGarbage)
                foreach (var position in _matchedCells)
                    if (_board.GetKind(position.ColumnIndex, position.RowIndex) == PanelKind.Shock)
                        shockPanels++;
            if (shockPanels >= 3)
                chain.Combos.Add(new ChainCombo(++_nextAttackSequence, shockPanels, anchor, AttackSource.Shock));
            _pendingClears.Add(new ClearBatch(Tick + Config.PopTick(count), count, chain.Depth, IsNearTop, anchor));
            _board.BeginClear(_matchedCells, chain.Id, Tick, Config, _generator, _events);
            PublishPreparedAttack(chain, count, shockPanels, anchor);
            if (count >= 4)
                _events.Add(new PuzzleEvent(PuzzleEventKind.Combo, Tick, anchor, panelCount: count));
            if (chain.Depth >= 2)
                _events.Add(new PuzzleEvent(PuzzleEventKind.Chain, Tick, anchor, chainDepth: chain.Depth));
        }

        private void PublishPreparedAttack(ActiveChain chain, int count, int shockPanels, BoardPosition anchor)
        {
            PublishAttack(PuzzleEventKind.AttackPrepared, AttackSource.Chain, chain.Depth, anchor);
            PublishAttack(PuzzleEventKind.AttackPrepared, AttackSource.Shock, shockPanels, anchor);
            PublishAttack(PuzzleEventKind.AttackPrepared, AttackSource.Combo, count, anchor);
        }

        private void PublishAttack(PuzzleEventKind kind, AttackSource source, int count, BoardPosition anchor)
        {
            _attackShapes.Clear();
            AttackRules.AddAttack(source, count, Config.Rules, _attackShapes);
            foreach (var size in _attackShapes)
            {
                PublishAttackPart(kind, new AttackPart(size, source, count), anchor);
                if (kind == PuzzleEventKind.AttackConfirmed)
                    _confirmedParts.Add(new AttackPart(size, source, count));
            }
        }

        private void PublishAttackPart(PuzzleEventKind kind, AttackPart part, BoardPosition anchor)
        {
            _events.Add(new PuzzleEvent(kind, Tick, anchor, size: part.Size, source: part.Source,
                panelCount: part.Source is AttackSource.Combo or AttackSource.Shock ? part.Count : 0,
                chainDepth: part.Source == AttackSource.Chain ? part.Count : 0, power: part.Size.Area));
        }

        private ActiveChain FindOrMergeChainForCurrentClear()
        {
            ActiveChain primary = null;
            foreach (var position in _matchedCells)
            {
                var cause = _board.CauseAt(position);
                foreach (var chain in _activeChains)
                    if (chain.Id == cause && (primary == null || chain.Depth > primary.Depth ||
                        (chain.Depth == primary.Depth && chain.Id < primary.Id)))
                        primary = chain;
            }

            if (primary == null)
            {
                primary = new ActiveChain(++_nextChainId);
                _activeChains.Add(primary);
                return primary;
            }

            foreach (var position in _matchedCells)
            {
                var cause = _board.CauseAt(position);
                if (cause == 0 || cause == primary.Id)
                    continue;
                for (var index = 0; index < _activeChains.Count; index++)
                {
                    var other = _activeChains[index];
                    if (other.Id != cause)
                        continue;
                    primary.Combos.AddRange(other.Combos);
                    _board.MergeCause(cause, primary.Id);
                    _activeChains.RemoveAt(index);
                    break;
                }
            }
            return primary;
        }

        private void CommitCompletedClears()
        {
            // A short clear started later can finish before a large one.
            for (var index = 0; index < _pendingClears.Count;)
            {
                var batch = _pendingClears[index];
                if (batch.EndTick > Tick)
                {
                    index++;
                    continue;
                }
                _pendingClears.RemoveAt(index);
                Score += (long)Config.PanelPoints * batch.Count
                    + (long)Config.ComboExtraPoints * Math.Max(0, batch.Count - 3)
                    + (long)Config.ChainExtraPoints * (batch.Depth - 1);
                _events.Add(new PuzzleEvent(PuzzleEventKind.ClearCommitted, Tick, batch.Anchor,
                    panelCount: batch.Count, chainDepth: batch.Depth));
                _board.CountClearBatchForLockedPanels(Tick, _events);
                LastClear = new ClearFeedback(Tick, batch.Count, batch.Depth);
                AwardStopTime(batch);
            }
        }

        private void AwardStopTime(ClearBatch batch)
        {
            if (!Config.Rules.EnableStopTime || (batch.Count < 4 && batch.Depth < 2))
                return;
            var stop = Config.StopTicks(batch.Count, batch.Depth, batch.WasNearTop);
            _stopTicksRemaining = Math.Max(_stopTicksRemaining, stop);
            if (stop > 0)
                _events.Add(new PuzzleEvent(PuzzleEventKind.Stop, Tick, batch.Anchor, durationTicks: stop));
        }

        private void CloseChains()
        {
            for (var index = 0; index < _activeChains.Count;)
            {
                var chain = _activeChains[index];
                if (_board.HasCause(chain.Id))
                {
                    index++;
                    continue;
                }

                _activeChains.RemoveAt(index);
                _confirmedParts.Clear();
                PublishAttack(PuzzleEventKind.AttackConfirmed, AttackSource.Chain, chain.Depth, chain.Anchor);
                chain.Combos.Sort(CompareComboOrder);
                foreach (var combo in chain.Combos)
                    if (combo.Source == AttackSource.Shock)
                        PublishAttack(PuzzleEventKind.AttackConfirmed, combo.Source, combo.Count, combo.Anchor);
                foreach (var combo in chain.Combos)
                    if (combo.Source == AttackSource.Combo)
                        PublishAttack(PuzzleEventKind.AttackConfirmed, combo.Source, combo.Count, combo.Anchor);
                ApplyOffensiveAttack(chain.Anchor);
            }
        }

        private void ApplyOffensiveAttack(BoardPosition anchor)
        {
            var generatedPower = 0;
            foreach (var part in _confirmedParts)
                generatedPower += part.Size.Area;
            if (generatedPower == 0)
                return;

            var cancelledPower = Config.Rules.EnableAttackCancellation ? CancelIncomingPower(generatedPower) : 0;
            if (cancelledPower > 0)
                _events.Add(new PuzzleEvent(PuzzleEventKind.AttackCancelled, Tick, anchor, power: cancelledPower));

            if (_isVersus)
            {
                var spend = cancelledPower;
                foreach (var part in _confirmedParts)
                {
                    var spent = Math.Min(spend, part.Size.Area);
                    spend -= spent;
                    var remaining = part.Size.Area - spent;
                    if (remaining == part.Size.Area)
                        _outgoingGarbage.Add(part);
                    else if (remaining > 0)
                    {
                        AttackRules.SplitRemainder(part.Size, remaining, out var primary, out var tail);
                        _outgoingGarbage.Add(new AttackPart(primary, part.Source, part.Count));
                        if (tail.IsValid)
                            _outgoingGarbage.Add(new AttackPart(tail, part.Source, part.Count));
                    }
                }
            }

            var outgoingPower = generatedPower - cancelledPower;
            if (outgoingPower > 0)
                _events.Add(new PuzzleEvent(PuzzleEventKind.AttackExcess, Tick, anchor, power: outgoingPower));
            var delay = _pressure?.DelayNextVolley(Tick, outgoingPower) ?? 0;
            if (delay > 0)
                _events.Add(new PuzzleEvent(PuzzleEventKind.RivalDelayed, Tick, anchor, durationTicks: delay));
        }

        private int CancelIncomingPower(int availablePower)
        {
            var remainingPower = availablePower;
            while (remainingPower > 0 && _pendingGarbage.Count > 0)
            {
                var attack = _pendingGarbage[0];
                var spent = Math.Min(remainingPower, attack.Size.Area);
                remainingPower -= spent;
                if (spent == attack.Size.Area)
                {
                    _pendingGarbage.RemoveAt(0);
                    continue;
                }

                AttackRules.SplitRemainder(attack.Size, attack.Size.Area - spent, out var primary, out var tail);
                _pendingGarbage[0] = attack.WithSize(primary, attack.Column);
                if (tail.IsValid)
                    _pendingGarbage.Insert(1, attack.WithSize(tail, attack.Column));
            }
            return availablePower - remainingPower;
        }

        private static int CompareComboOrder(ChainCombo first, ChainCombo second) => first.Sequence.CompareTo(second.Sequence);

        private void ScheduleSurvivalPressureVolley()
        {
            if (_pressure == null || _pendingGarbage.Count >= Config.Pressure.QueueAdmissionLimit)
                return;
            _attackShapes.Clear();
            if (!_pressure.TryEmit(Tick, _attackShapes))
                return;

            _chargeStartTick = Tick;
            var warningTicks = NextVolleyWarningTicks();
            foreach (var size in _attackShapes)
                QueueVolleyPart(size, warningTicks, _pressure.LastSource, _pressure.LastCount, IncomingAttackOrigin.SurvivalPressure);
        }

        internal void DeliverOutgoingGarbageTo(PuzzleSession recipient)
        {
            if (_outgoingGarbage.Count == 0)
                return;

            var warningTicks = recipient.NextVolleyWarningTicks();
            foreach (var part in _outgoingGarbage)
            {
                recipient.QueueVolleyPart(part.Size, warningTicks, part.Source, part.Count, IncomingAttackOrigin.Participant);
                PublishAttackPart(PuzzleEventKind.AttackTransferred, part, default);
            }
            _outgoingGarbage.Clear();
        }

        private int NextVolleyWarningTicks()
        {
            if (_delivery == null)
                throw new InvalidOperationException("Garbage delivery settings must be specified for incoming volleys.");
            return _receivedVolleys++ == 0 ? _delivery.FirstWarningTicks : _delivery.WarningTicks;
        }

        private void QueueVolleyPart(GarbageSize size, int warningTicks, AttackSource source, int count,
            IncomingAttackOrigin origin = IncomingAttackOrigin.Scenario)
        {
            var column = _nextGarbageColumnOffset % (ColumnCount - size.Width + 1);
            _nextGarbageColumnOffset++;
            EnqueueAttack(size, column, Tick + warningTicks, source, count, origin);
        }

        private void TryDeliverQueuedGarbage()
        {
            if (_pendingGarbage.Count == 0 || NextAttackWaitReason != AttackWaitReason.None)
                return;
            var attack = _pendingGarbage[0];
            _board.TryAddGarbage(attack.Size, attack.Column, RowCount, Tick, entering: true);
            _pendingGarbage.RemoveAt(0);
            _events.Add(new PuzzleEvent(PuzzleEventKind.GarbageEntered, Tick,
                new BoardPosition(attack.Column, RowCount), size: attack.Size));
        }

        private void EndRun()
        {
            Status = PuzzleStatus.GameOver;
            Result = new RunResult(RunId, Score);
            _events.Add(new PuzzleEvent(PuzzleEventKind.Defeat, Tick, new BoardPosition(0, RowCount - 1)));
        }

        internal void WriteCompetitiveState(BinaryWriter writer)
        {
            _board.WriteState(writer);
            _generator.WriteState(writer);
            foreach (var panel in _preview)
                writer.Write((int)panel);
            writer.Write(Tick);
            writer.Write(Score);
            writer.Write((int)Status);
            writer.Write(BestChain);
            writer.Write(ConvertedLayers);
            writer.Write(_riseUnits);
            writer.Write(_nextChainId);
            writer.Write(_nextAttackSequence);
            writer.Write(_nextGarbageColumnOffset);
            writer.Write(_dangerTicksRemaining);
            writer.Write(_stopTicksRemaining);
            writer.Write(_raiseRequested);
            writer.Write(_wasNearTop);
            writer.Write(_earliestDeliveryTick);
            writer.Write(_bufferedRaiseUntil);
            writer.Write(_receivedVolleys);
            writer.Write(_pendingClears.Count);
            foreach (var batch in _pendingClears)
            {
                writer.Write(batch.EndTick);
                writer.Write(batch.Count);
                writer.Write(batch.Depth);
                writer.Write(batch.WasNearTop);
                writer.Write(batch.Anchor.ColumnIndex);
                writer.Write(batch.Anchor.RowIndex);
            }
            writer.Write(_activeChains.Count);
            foreach (var chain in _activeChains)
            {
                writer.Write(chain.Id);
                writer.Write(chain.Depth);
                writer.Write(chain.Anchor.ColumnIndex);
                writer.Write(chain.Anchor.RowIndex);
                writer.Write(chain.Combos.Count);
                foreach (var combo in chain.Combos)
                {
                    writer.Write(combo.Sequence);
                    writer.Write(combo.Count);
                    writer.Write((int)combo.Source);
                    writer.Write(combo.Anchor.ColumnIndex);
                    writer.Write(combo.Anchor.RowIndex);
                }
            }
            writer.Write(_pendingGarbage.Count);
            foreach (var attack in _pendingGarbage)
            {
                writer.Write(attack.Size.Width);
                writer.Write(attack.Size.Height);
                writer.Write((int)attack.Size.Kind);
                writer.Write(attack.ReadyTick);
                writer.Write(attack.Column);
                writer.Write((int)attack.Source);
                writer.Write((int)attack.Origin);
                writer.Write(attack.PanelCount);
                writer.Write(attack.ChainDepth);
            }
        }
    }
}
