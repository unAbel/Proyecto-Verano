using System;
using System.Collections.Generic;
using ChainFall.Features.Puzzle.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace ChainFall.Features.Puzzle.Presentation
{
    public sealed class PuzzleBoardView : MonoBehaviour
    {
        [SerializeField] private RectTransform _boardRect;
        [SerializeField] private RectTransform _motionRoot;
        [SerializeField] private RectTransform _panelLayer;
        [SerializeField] private RectTransform _garbageLayer;
        [SerializeField] private RectTransform _previewDivider;
        [SerializeField] private RectTransform _previewBed;
        [SerializeField] private Image _activeSelection;
        [SerializeField] private Image _neighborSelection;
        [SerializeField] private Image _dangerRail;
        [SerializeField] private Image _dangerCountdown;
        [SerializeField] private Image[] _dangerColumns;
        [SerializeField] private PanelView _panelPrefab;
        [SerializeField] private GarbageView _garbagePrefab;

        private readonly Dictionary<int, PanelView> _panels = new(PuzzleConfig.RowCount * PuzzleConfig.ColumnCount);
        private readonly Dictionary<int, GarbageView> _garbage = new(PuzzleConfig.StorageRows * 2);
        private readonly Dictionary<int, long> _landings = new();
        private readonly int[] _columnTops = new int[PuzzleConfig.ColumnCount];
        private readonly Stack<PanelView> _unusedPanels = new();
        private readonly Stack<GarbageView> _unusedGarbage = new();
        private readonly HashSet<int> _visibleIds = new();
        private readonly List<int> _retiredIds = new();
        private readonly PanelView[] _preview = new PanelView[PuzzleConfig.ColumnCount];
        private readonly PanelSnapshot[] _visiblePanels = new PanelSnapshot[PuzzleConfig.ColumnCount * PuzzleConfig.RowCount];
        private float _rise;
        private float _lastCellSize;

        public float CellSize => _boardRect.rect.width / PuzzleConfig.ColumnCount;
        public RectTransform Bounds => _boardRect;
        public RectTransform MotionRoot => _motionRoot;

        internal PuzzleBoardView CreatePassiveCopy(Transform parent)
        {
            if (_preview[0] != null)
                throw new InvalidOperationException("Clone the authored board before warming its pools.");
            var opponent = Instantiate(this, parent, false);
            opponent.name = "Opponent";
            opponent.GetComponent<PuzzleInputView>().enabled = false;
            opponent.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            opponent.Initialize();
            foreach (var graphic in opponent.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            opponent.gameObject.SetActive(false);
            return opponent;
        }

        public void Initialize()
        {
            if (!_boardRect || !_motionRoot || !_panelLayer || !_garbageLayer || !_previewDivider ||
                !_previewBed || !_activeSelection || !_neighborSelection || !_dangerRail || !_panelPrefab || !_garbagePrefab)
                throw new InvalidOperationException("Puzzle board references are incomplete.");

            for (var i = 0; i < _visiblePanels.Length; i++)
                _unusedPanels.Push(Spawn(_panelPrefab, _panelLayer, false));
            for (var i = 0; i < _preview.Length; i++)
                _preview[i] = Spawn(_panelPrefab, _panelLayer, true);
            // Warm common garbage counts. The pool grows to the observed peak for smaller shapes.
            for (var i = 0; i < 12; i++)
                _unusedGarbage.Push(Spawn(_garbagePrefab, _garbageLayer, false));
        }

        public void ResetForRun()
        {
            _visibleIds.Clear();
            _landings.Clear();
            RetireMissing(_panels, _unusedPanels);
            RetireMissing(_garbage, _unusedGarbage);
            SetSelection(null, null, Color.clear);
        }

        public void Receive(PuzzleEvent signal)
        {
            if (signal.Kind is PuzzleEventKind.Land or PuzzleEventKind.GarbageImpact)
                _landings[signal.EntityId] = signal.Tick;
        }

        public void Render(IPuzzleReadView session, double time, PuzzleTheme theme)
        {
            _rise = (float)session.RiseFraction;
            var size = CellSize;
            if (!Mathf.Approximately(_lastCellSize, size))
            {
                _lastCellSize = size;
                _previewDivider.anchoredPosition = Vector2.up * size;
                _previewBed.sizeDelta = new Vector2(0, size);
            }
            for (var column = 0; column < _columnTops.Length; column++)
                _columnTops[column] = session.ReadColumnTop(column);
            ReadAndRenderPanels(session, time, size, theme);
            RenderGarbage(session, time, size, theme);
            RenderDanger(session, time, theme);
            _landings.Clear();
        }

        public Vector2 CellPoint(BoardPosition position) =>
            new Vector2(position.ColumnIndex + .5f, position.RowIndex + 1.5f + _rise) * CellSize;

        public void SetSelection(BoardPosition? selection, BoardPosition? neighbor, Color color)
        {
            SetBracket(_activeSelection, selection, color);
            var dim = color;
            dim.a *= .52f;
            SetBracket(_neighborSelection, neighbor, dim);
        }

        public bool TryGetLocalPoint(Vector2 screenPoint, Camera camera, out Vector2 localPoint) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_boardRect, screenPoint, camera, out localPoint);

        public bool TryGetBoardPosition(Vector2 localPoint, out BoardPosition position)
        {
            position = default;
            var size = CellSize;
            if (size <= 0 || !_boardRect.rect.Contains(localPoint))
                return false;

            var point = localPoint - _boardRect.rect.min;
            var column = Mathf.FloorToInt(point.x / size);
            var row = Mathf.FloorToInt(point.y / size - 1f - _rise);
            if ((uint)row >= PuzzleConfig.RowCount || (uint)column >= PuzzleConfig.ColumnCount)
                return false;

            position = new BoardPosition(column, row);
            return true;
        }

        private void ReadAndRenderPanels(IPuzzleReadView session, double time, float size, PuzzleTheme theme)
        {
            _visibleIds.Clear();
            for (var row = 0; row < PuzzleConfig.RowCount; row++)
            for (var column = 0; column < PuzzleConfig.ColumnCount; column++)
            {
                var panel = session.ReadPanel(column, row);
                _visiblePanels[row * PuzzleConfig.ColumnCount + column] = panel;
                if (panel.Id != 0)
                    _visibleIds.Add(panel.Id);
            }
            RetireMissing(_panels, _unusedPanels);

            for (var column = 0; column < PuzzleConfig.ColumnCount; column++)
            {
                _preview[column].RenderPreview(session.ReadPreview(column), column, _rise, size, theme);
                for (var row = 0; row < PuzzleConfig.RowCount; row++)
                {
                    var panel = _visiblePanels[row * PuzzleConfig.ColumnCount + column];
                    if (panel.Id == 0)
                        continue;
                    if (!_panels.TryGetValue(panel.Id, out var view))
                    {
                        view = _unusedPanels.Pop();
                        view.ResetForReuse();
                        view.gameObject.SetActive(true);
                        _panels.Add(panel.Id, view);
                    }
                    if (_landings.TryGetValue(panel.Id, out var landingTick))
                        view.NotifyLand(landingTick);
                    view.Render(panel, new BoardPosition(column, row), session.InsertedRows, time, _rise, size, theme,
                        DangerAt(session, _columnTops[column], row));
                }
            }
        }

        private void RenderGarbage(IPuzzleReadView session, double time, float size, PuzzleTheme theme)
        {
            _visibleIds.Clear();
            for (var i = 0; i < session.GarbageCount; i++)
                _visibleIds.Add(session.ReadGarbage(i).Id);
            RetireMissing(_garbage, _unusedGarbage);
            for (var i = 0; i < session.GarbageCount; i++)
            {
                var block = session.ReadGarbage(i);
                if (!_garbage.TryGetValue(block.Id, out var view))
                {
                    view = _unusedGarbage.Count > 0 ? _unusedGarbage.Pop() : Spawn(_garbagePrefab, _garbageLayer, false);
                    view.ResetForReuse();
                    view.gameObject.SetActive(true);
                    _garbage.Add(block.Id, view);
                }
                if (_landings.TryGetValue(block.Id, out var landingTick))
                    view.NotifyLand(landingTick);
                var danger = 0f;
                var top = block.Position.RowIndex + block.Size.Height - 1;
                for (var column = block.Position.ColumnIndex; column < block.Position.ColumnIndex + block.Size.Width; column++)
                    danger = Mathf.Max(danger, DangerAt(session, _columnTops[column], top));
                view.Render(block, time, _rise, size, theme, danger);
            }
        }

        internal static float DangerAt(IPuzzleReadView session, int top, int row)
        {
            if (top < PuzzleConfig.RowCount - 2 || row < PuzzleConfig.RowCount - 2 ||
                row < top - 1 || session.Status == PuzzleStatus.GameOver)
                return 0;
            return top >= PuzzleConfig.RowCount - 1 ? .62f + .38f * (1 - (float)session.DangerFraction) : .43f;
        }

        private void RenderDanger(IPuzzleReadView session, double time, PuzzleTheme theme)
        {
            var critical = session.IsInDanger && session.Status != PuzzleStatus.GameOver;
            if (_dangerCountdown)
            {
                _dangerCountdown.enabled = critical;
                _dangerCountdown.fillAmount = (float)session.DangerFraction;
                _dangerCountdown.color = session.IsGraceProtected ? theme.Accent : theme.Danger;
            }
            if (_dangerColumns != null)
                for (var column = 0; column < _dangerColumns.Length; column++)
                {
                    var columnImage = _dangerColumns[column];
                    var severity = DangerAt(session, _columnTops[column], _columnTops[column]);
                    columnImage.enabled = severity > 0;
                    var color = theme.Danger;
                    color.a = severity;
                    columnImage.color = color;
                }
            var warning = session.IsNearTop && session.Status != PuzzleStatus.GameOver;
            if (_dangerRail.enabled != warning)
                _dangerRail.enabled = warning;
            if (!warning)
                return;
            var danger = theme.Danger;
            var urgency = session.IsInDanger ? 1 - (float)session.DangerFraction : 0;
            var pulse = .5f + .5f * Mathf.Sin((float)(time % theme.DangerPulseTicks) / theme.DangerPulseTicks * 2 * Mathf.PI);
            danger.a = Mathf.Clamp01(.46f + .35f * urgency + pulse * .19f);
            _dangerRail.color = danger;
        }

        private void SetBracket(Image image, BoardPosition? position, Color color)
        {
            var shown = position.HasValue;
            if (image.enabled != shown)
                image.enabled = shown;
            if (!shown)
                return;
            image.color = color;
            image.rectTransform.sizeDelta = Vector2.one * (CellSize * .96f);
            image.rectTransform.anchoredPosition = CellPoint(position.Value);
        }

        private T Spawn<T>(T prefab, RectTransform parent, bool visible) where T : Component
        {
            var instance = Instantiate(prefab, parent);
            instance.gameObject.SetActive(visible);
            return instance;
        }

        private void RetireMissing<T>(Dictionary<int, T> active, Stack<T> inactive) where T : Component
        {
            _retiredIds.Clear();
            foreach (var pair in active)
                if (!_visibleIds.Contains(pair.Key))
                    _retiredIds.Add(pair.Key);
            foreach (var id in _retiredIds)
            {
                var item = active[id];
                item.gameObject.SetActive(false);
                inactive.Push(item);
                active.Remove(id);
            }
        }
    }
}
