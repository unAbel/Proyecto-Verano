using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ChainFall.Features.Puzzle.Presentation
{
    public sealed class PuzzleInputView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField, Range(.1f, .5f)] private float _firstStepCells = .22f;
        [SerializeField, Range(1, 2)] private float _horizontalDominance = 1.25f;
        [SerializeField, Range(.5f, 1.25f)] private float _repeatStepCells = .90f;
        [SerializeField, Range(.25f, .65f)] private float _reverseStepCells = .46f;
        [SerializeField, Range(.4f, 1f)] private float _verticalCancelCells = .65f;
        [SerializeField, Range(1, 12)] private int _bufferTicks = 8;

        private PuzzleBoardView _board;
        private PuzzlePlayerInput _playerInput;
        private IPuzzleReadView _state => _playerInput?.Board;
        private BoardPosition _anchor;
        private int _anchorId;
        private long _rowsSeenAtAnchor;
        private int? _pointer;
        private bool _axisLocked;
        private int _lastDirection;
        private Vector2 _pointerStart;
        private Vector2 _lastPointerPosition;
        private float _crossingX;
        private long _bufferExpiresAtTick;
        private int _bufferDirection;
        private int _bufferNeighborId;
        private int _candidateSwapDirection;

        public void Initialize(PuzzleBoardView board) => _board = board;

        public void Bind(PuzzlePlayerInput playerInput)
        {
            CancelGesture();
            _playerInput = playerInput;
        }

        public void CancelGesture()
        {
            _pointer = null;
            _bufferDirection = 0;
            _candidateSwapDirection = 0;
        }

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_state?.Status != PuzzleStatus.Playing || _pointer.HasValue ||
                eventData.button != PointerEventData.InputButton.Left ||
                !TrySample(eventData, out var point) || !_board.TryGetBoardPosition(point, out var hit))
                return;

            var panel = _state.ReadPanel(hit.ColumnIndex, hit.RowIndex);
            if (panel.IsGarbage || panel.Phase is not (PanelPhase.Stable or PanelPhase.Swapping))
                return;
            var left = new BoardPosition(hit.ColumnIndex - 1, hit.RowIndex);
            var right = new BoardPosition(hit.ColumnIndex + 1, hit.RowIndex);
            var canGoLeft = CanSelectNeighbor(hit, panel, left);
            var canGoRight = CanSelectNeighbor(hit, panel, right);
            if (!canGoLeft && !canGoRight)
                return;

            _pointer = eventData.pointerId;
            _anchor = hit;
            _anchorId = panel.Id;
            _rowsSeenAtAnchor = _state.InsertedRows;
            _pointerStart = _lastPointerPosition = point;
            _crossingX = point.x;
            _lastDirection = 0;
            _axisLocked = false;
            _bufferDirection = 0;
            _candidateSwapDirection = canGoRight ? 1 : -1;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_pointer != eventData.pointerId || !TrySample(eventData, out _lastPointerPosition))
                return;
            TryAdvance();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_pointer != eventData.pointerId)
                return;
            _pointer = null;
            _candidateSwapDirection = 0;
        }

        public void OnEndDrag(PointerEventData eventData) => OnPointerUp(eventData);

        public void Advance()
        {
            if (_state.Status != PuzzleStatus.Playing)
            {
                CancelGesture();
                return;
            }
            if (_pointer.HasValue || _bufferDirection != 0)
                TryAdvance();
        }

        public void PresentSelection(PuzzleTheme theme)
        {
            if (!_pointer.HasValue)
            {
                _board.SetSelection(null, null, Color.clear);
                return;
            }
            var neighbor = new BoardPosition(_anchor.ColumnIndex + _candidateSwapDirection, _anchor.RowIndex);
            var anchor = _state.ReadPanel(_anchor.ColumnIndex, _anchor.RowIndex);
            BoardPosition? shown = _candidateSwapDirection != 0 && CanSelectNeighbor(_anchor, anchor, neighbor)
                ? neighbor : (BoardPosition?)null;
            var tint = _bufferDirection != 0 ? theme.Chain :
                shown.HasValue ? Color.Lerp(theme.Accent, Color.white, .38f) : theme.Accent;
            _board.SetSelection(_anchor, shown, tint);
        }

        private void TryAdvance()
        {
            if (!TrackAnchor())
                return;

            if (_bufferDirection != 0 && AdvanceBuffer())
                return;
            if (!_pointer.HasValue || _board.CellSize <= 0)
                return;

            var delta = _lastPointerPosition - _pointerStart;
            var size = _board.CellSize;
            if (!_axisLocked)
            {
                if (Mathf.Abs(delta.y) >= size * _verticalCancelCells && Mathf.Abs(delta.y) > Mathf.Abs(delta.x) * _horizontalDominance)
                {
                    CancelGesture();
                    return;
                }
                if (Mathf.Abs(delta.x) < size * _firstStepCells ||
                    Mathf.Abs(delta.x) < Mathf.Abs(delta.y) * _horizontalDominance)
                    return;
                _axisLocked = true;
            }

            var distance = (_lastPointerPosition.x - _crossingX) / size;
            var direction = distance >= 0 ? 1 : -1;
            var threshold = Threshold(direction);
            if (Mathf.Abs(distance) < threshold)
                return;
            _candidateSwapDirection = direction;
            TryStep(direction, size);
        }

        private bool TrackAnchor()
        {
            var risen = _state.InsertedRows - _rowsSeenAtAnchor;
            if (risen != 0)
            {
                var row = _anchor.RowIndex + risen;
                if (row >= PuzzleConfig.RowCount)
                {
                    CancelGesture();
                    return false;
                }
                _anchor = new BoardPosition(_anchor.ColumnIndex, (int)row);
                _rowsSeenAtAnchor = _state.InsertedRows;
            }
            var cell = _state.ReadPanel(_anchor.ColumnIndex, _anchor.RowIndex);
            if (!cell.IsGarbage && cell.Id == _anchorId && cell.Phase is (PanelPhase.Stable or PanelPhase.Swapping))
                return true;
            CancelGesture();
            return false;
        }

        private bool AdvanceBuffer()
        {
            var direction = _bufferDirection;
            var to = new BoardPosition(_anchor.ColumnIndex + direction, _anchor.RowIndex);
            var neighbor = _state.ReadPanel(to.ColumnIndex, to.RowIndex);
            if (_state.Tick > _bufferExpiresAtTick || neighbor.Id != _bufferNeighborId ||
                direction * (_lastPointerPosition.x - _crossingX) < _board.CellSize * Threshold(direction))
            {
                _bufferDirection = 0;
                return false;
            }
            if (_playerInput.TrySwap(_anchor, to))
                FinishStep(to, direction, _board.CellSize);
            return true;
        }

        private void TryStep(int direction, float size)
        {
            var to = new BoardPosition(_anchor.ColumnIndex + direction, _anchor.RowIndex);
            if ((uint)to.ColumnIndex >= PuzzleConfig.ColumnCount)
                return;
            if (_playerInput.TrySwap(_anchor, to))
            {
                FinishStep(to, direction, size);
                return;
            }

            var anchor = _state.ReadPanel(_anchor.ColumnIndex, _anchor.RowIndex);
            if (CanBufferSwap(anchor, to, out var neighborId))
            {
                _bufferDirection = direction;
                _bufferNeighborId = neighborId;
                _bufferExpiresAtTick = _state.Tick + _bufferTicks;
            }
        }

        private bool CanSelectNeighbor(BoardPosition from, PanelSnapshot anchor, BoardPosition to) =>
            _state.CanSwap(from, to) || CanBufferSwap(anchor, to, out _);

        private bool CanBufferSwap(PanelSnapshot anchor, BoardPosition to, out int neighborId)
        {
            neighborId = 0;
            if ((uint)to.ColumnIndex >= PuzzleConfig.ColumnCount)
                return false;
            var neighbor = _state.ReadPanel(to.ColumnIndex, to.RowIndex);
            neighborId = neighbor.Id;
            return !anchor.IsGarbage && !neighbor.IsGarbage && (anchor.Id != 0 || neighborId != 0)
                && (anchor.Phase == PanelPhase.Swapping || neighbor.Phase == PanelPhase.Swapping)
                && anchor.Phase is (PanelPhase.Swapping or PanelPhase.Stable)
                && neighbor.Phase is (PanelPhase.Swapping or PanelPhase.Stable);
        }

        private void FinishStep(BoardPosition to, int direction, float cellSize)
        {
            _crossingX += direction * Threshold(direction) * cellSize;
            _anchor = to;
            _lastDirection = direction;
            _bufferDirection = 0;
        }

        private float Threshold(int direction) => _lastDirection == 0 ? _firstStepCells
            : direction == _lastDirection ? _repeatStepCells : _reverseStepCells;

        private bool TrySample(PointerEventData data, out Vector2 point) =>
            _board.TryGetLocalPoint(data.position, data.pressEventCamera, out point);

        private void OnDisable() => CancelGesture();
    }
}
