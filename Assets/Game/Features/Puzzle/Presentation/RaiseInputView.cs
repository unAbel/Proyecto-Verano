using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ChainFall.Features.Puzzle.Presentation
{
    public sealed class RaiseInputView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IPointerExitHandler, ISubmitHandler
    {
        [SerializeField, Min(.05f)] private float _repeatDelaySeconds = .20f;
        [SerializeField, Range(0, PuzzleCommand.MaxRaiseBufferTicks)] private int _tapBufferTicks = 6;

        private PuzzlePlayerInput _playerInput;
        private int? _pointerId;
        private long _repeatAtTick;

        public void Bind(PuzzlePlayerInput playerInput)
        {
            Cancel();
            _playerInput = playerInput;
        }

        public void OnPointerDown(PointerEventData data)
        {
            if (_pointerId.HasValue || data.button != PointerEventData.InputButton.Left ||
                _playerInput?.Board.Status != PuzzleStatus.Playing)
                return;
            _pointerId = data.pointerId;
            _repeatAtTick = _playerInput.Board.Tick + Mathf.CeilToInt(_repeatDelaySeconds * PuzzleConfig.TicksPerSecond);
            _playerInput.RequestRaise(_tapBufferTicks);
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (_pointerId == data.pointerId)
                Cancel();
        }

        public void OnPointerExit(PointerEventData data) => OnPointerUp(data);
        public void OnSubmit(BaseEventData data) => _playerInput?.RequestRaise(_tapBufferTicks);
        public void Cancel() => _pointerId = null;
        private void OnDisable() => Cancel();

        public void Advance()
        {
            if (_pointerId.HasValue && _playerInput.Board.Tick >= _repeatAtTick)
                _playerInput.RequestRaise();
        }
    }
}
