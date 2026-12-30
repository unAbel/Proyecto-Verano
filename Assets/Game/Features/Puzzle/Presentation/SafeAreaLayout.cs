using ChainFall.Features.Puzzle.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace ChainFall.Features.Puzzle.Presentation
{
    public sealed class SafeAreaLayout : MonoBehaviour
    {
        [SerializeField] private RectTransform _safeArea;
        [SerializeField] private RectTransform _hud;
        [SerializeField] private RectTransform _board;
        [SerializeField] private RectTransform _controls;
        [SerializeField, Min(0)] private float _maxBoardWidth = 990;
        [SerializeField, Min(0)] private float _hudHeight = 174;
        [SerializeField, Min(0)] private float _controlsHeight = 91;
        [SerializeField, Min(0)] private float _spacing = 12;

        private Vector2 _lastCanvasSize;
        private Vector2Int _lastScreenSize;
        private Rect _lastSafeArea;

        internal void FitBackdrop()
        {
            var backdrop = _safeArea.parent.Find("PortraitInk")?.GetComponent<Image>();
            if (!backdrop || !backdrop.sprite)
            {
                Debug.LogWarning("Missing portrait backdrop.", this);
                return;
            }
            var fitter = backdrop.GetComponent<AspectRatioFitter>();
            if (!fitter) fitter = backdrop.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectRatio = backdrop.sprite.rect.width / backdrop.sprite.rect.height;
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }

        public bool RefreshIfNeeded()
        {
            var screen = new Vector2Int(Screen.width, Screen.height);
            var canvasSize = ((RectTransform)_safeArea.parent).rect.size;
            var safe = Screen.safeArea;
            if (screen.x <= 0 || screen.y <= 0 ||
                (_lastCanvasSize == canvasSize && _lastScreenSize == screen && _lastSafeArea == safe))
                return false;

            _lastCanvasSize = canvasSize;
            _lastScreenSize = screen;
            _lastSafeArea = safe;
            var safeMin = new Vector2(safe.xMin / screen.x, safe.yMin / screen.y);
            var safeMax = new Vector2(safe.xMax / screen.x, safe.yMax / screen.y);
            _safeArea.anchorMin = safeMin;
            _safeArea.anchorMax = safeMax;
            _safeArea.offsetMin = _safeArea.offsetMax = Vector2.zero;
            _safeArea.ForceUpdateRectTransforms();
            Apply(_safeArea.rect.size);
            return true;
        }

        private RectTransform _opponent;

        public void ShowOpponent(RectTransform opponent)
        {
            _opponent = opponent;
            _hud.gameObject.SetActive(!opponent);
            Apply(_safeArea.rect.size);
        }

        internal static Vector2 CompetitiveSizes(Vector2 area)
        {
            var local = Mathf.Min(area.x * .92f, area.y * .63f * 6 / 13);
            var remote = Mathf.Min(area.x * .36f, area.y * .258f * 6 / 13);
            return new Vector2(local, remote);
        }

        public void Apply(Vector2 available)
        {
            if (_opponent)
            {
                var sizes = CompetitiveSizes(available);
                Set(_controls, Mathf.Min(available.x * .94f, sizes.x * 1.28f), available.y * .058f, available.y * .006f);
                Set(_board, sizes.x, sizes.x * 13 / 6, available.y * .075f);
                Set(_opponent, sizes.y, sizes.y * 13 / 6, available.y * .727f);
                _opponent.anchoredPosition += Vector2.right * available.x * .245f;
                return;
            }
            var gutter = Mathf.Min(42, available.x * .056f);
            var uiScale = Mathf.Clamp(available.y / 1920, .50f, 1.20f);
            var hud = _hudHeight * uiScale;
            var controls = _controlsHeight * uiScale;
            var spacing = _spacing * uiScale;
            var boardRows = PuzzleConfig.RowCount + 1;
            var width = Mathf.Max(0, Mathf.Min(_maxBoardWidth, available.x - gutter * 2,
                (available.y - hud - controls - spacing * 4) * PuzzleConfig.ColumnCount / boardRows));
            var boardHeight = width * boardRows / PuzzleConfig.ColumnCount;
            var occupied = controls + boardHeight + hud + 2 * spacing;
            var bottom = Mathf.Max(0, (available.y - occupied) * .48f);

            Set(_controls, width, controls, bottom);
            Set(_board, width, boardHeight, bottom + controls + spacing);
            Set(_hud, width, hud, bottom + controls + spacing * 2 + boardHeight);
        }

        private static void Set(RectTransform rect, float width, float height, float bottom)
        {
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(0, bottom);
        }
    }
}
