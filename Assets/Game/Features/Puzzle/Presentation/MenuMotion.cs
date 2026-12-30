using UnityEngine;
using UnityEngine.EventSystems;

namespace ChainFall.Features.Puzzle.Presentation
{
    internal sealed class MenuMotion : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private float _start;
        private bool _pressed;
        private bool _moving;
        private float _delay;

        public void Enter(float delay)
        {
            _start = Time.unscaledTime;
            _delay = delay;
            _pressed = false;
            _moving = true;
        }

        private void OnDisable() => transform.localScale = Vector3.one;

        public void OnPointerDown(PointerEventData data)
        {
            _pressed = true;
            _moving = true;
        }

        public void OnPointerExit(PointerEventData data) => _pressed = false;
        public void OnPointerUp(PointerEventData data) => _pressed = false;

        private void Update()
        {
            if (!_moving) return;
            var progress = Mathf.Clamp01((Time.unscaledTime - _start - _delay) / .19f);
            var target = _pressed ? .945f : Mathf.SmoothStep(.90f, 1, progress);
            var scale = Mathf.MoveTowards(transform.localScale.x, target, Time.unscaledDeltaTime * 2);
            transform.localScale = Vector3.one * scale;
            if (!_pressed && scale == 1 && progress == 1) _moving = false;
        }
    }
}
