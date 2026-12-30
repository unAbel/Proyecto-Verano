using ChainFall.Features.Puzzle.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace ChainFall.Features.Puzzle.Presentation
{
    public sealed class GarbageView : MonoBehaviour
    {
        [SerializeField] private RectTransform _rect;
        [SerializeField] private Image _shell;
        [SerializeField] private Image _fracture;
        [SerializeField] private Image[] _seams;
        [SerializeField] private Image[] _revealPanels;
        private double _landTick = double.NegativeInfinity;
        private RectTransform _chainDecoration;
        private Text _metalBadge;
        private int _height;
        private float _cellSize;

        public void ResetForReuse()
        {
            _landTick = double.NegativeInfinity;
            _rect.localScale = Vector3.one;
        }

        public void NotifyLand(long tick) => _landTick = tick;

        public void Render(GarbageSnapshot block, double time, float rise, float size, PuzzleTheme theme, float dangerStrength = 0)
        {
            var row = (float)block.Position.RowIndex;
            if (block.Phase == GarbagePhase.Falling)
                row = Mathf.LerpUnclamped(block.FromRow, row,
                    theme.Fall.Evaluate(PanelView.Ratio(time, block.StartTick, block.EndTick)));
            var width = block.Size.Width;
            var height = block.Size.Height;
            var center = new Vector2(block.Position.ColumnIndex + width * .5f, row + 1 + rise + height * .5f) * size;
            if (block.Phase == GarbagePhase.Resting && dangerStrength > 0)
                center += theme.DangerOffset(time, block.Id, dangerStrength) * size * .73f;
            var landAge = (float)(time - _landTick) / theme.GarbageLandTicks;
            var squash = landAge >= 0 && landAge < 1 ? theme.Pulse.Evaluate(landAge) * theme.GarbageSquash : 0;
            var scale = new Vector3(1 + squash * .24f, 1 - squash, 1);
            if (_rect.localScale != scale)
                _rect.localScale = scale;
            if (_rect.anchoredPosition != center)
                _rect.anchoredPosition = center;
            var extent = new Vector2(width - .065f, height - .08f) * size;
            if (_rect.sizeDelta != extent)
                _rect.sizeDelta = extent;

            if (_height != height || !Mathf.Approximately(_cellSize, size))
            {
                _height = height;
                _cellSize = size;
                for (var i = 0; i < _seams.Length; i++)
                {
                    var visible = i < height - 1;
                    _seams[i].enabled = visible;
                    if (visible)
                        _seams[i].rectTransform.anchoredPosition = Vector2.up * ((i + 1) * size);
                }
                _fracture.rectTransform.sizeDelta = new Vector2(extent.x * .88f, size * .32f);
                _fracture.rectTransform.anchoredPosition = Vector2.up * (size * .52f);
            }

            var converting = block.Phase == GarbagePhase.Converting;
            var progress = PanelView.Ratio(time, block.StartTick, block.EndTick);
            var fracture = theme.Conversion;
            fracture.a = converting ? Mathf.SmoothStep(.08f, 1, progress) : 0;
            if (_fracture.enabled != converting)
                _fracture.enabled = converting;
            if (_fracture.color != fracture)
                _fracture.color = fracture;
            var shell = Color.Lerp(theme.GarbageTint(block.Size.Kind), theme.Danger, dangerStrength * .27f);
            RenderType(block.Size.Kind, theme);
            RenderReveal(block, time, size, theme, converting);
            if (_shell.color != shell)
                _shell.color = shell;
        }

        private void RenderType(GarbageKind kind, PuzzleTheme theme)
        {
            if (kind == GarbageKind.Metal && !_metalBadge)
            {
                _metalBadge = PieceBadge.Create(_rect, "MetalStamp", new Vector2(.15f, .66f), new Vector2(.85f, .94f), "METAL");
                _metalBadge.color = new Color(.12f, .21f, .30f);
            }
            if (_metalBadge)
                _metalBadge.enabled = kind == GarbageKind.Metal;
            if (kind == GarbageKind.Chained && !_chainDecoration)
            {
                _chainDecoration = PieceBadge.Bar(_rect, "ChainLinks", Vector2.zero, Vector2.one, Color.clear).rectTransform;
                for (var index = 0; index < 7; index++)
                {
                    var x = .13f + index * .106f;
                    var link = PieceBadge.Bar(_chainDecoration, "Link", new Vector2(x - .05f, .45f),
                        new Vector2(x + .05f, .55f), theme.LockAccent);
                    link.rectTransform.localRotation = Quaternion.Euler(0, 0, index % 2 == 0 ? 25 : -25);
                }
                PieceBadge.CreateLock(_chainDecoration, new Vector2(.37f, .51f), new Vector2(.63f, .91f), theme.LockAccent);
            }
            if (_chainDecoration && _chainDecoration.gameObject.activeSelf != (kind == GarbageKind.Chained))
                _chainDecoration.gameObject.SetActive(kind == GarbageKind.Chained);
        }

        private void RenderReveal(GarbageSnapshot block, double time, float size, PuzzleTheme theme, bool converting)
        {
            var progress = PanelView.Ratio(time, block.RevealTick, block.EndTick);
            for (var i = 0; i < _revealPanels.Length; i++)
            {
                var tile = _revealPanels[i];
                var visible = converting && time >= block.RevealTick && i < block.Size.Width;
                if (tile.enabled != visible)
                    tile.enabled = visible;
                if (!visible)
                    continue;

                var kind = block.ReadRevealedPanel(i);
                if (kind == PanelKind.Empty)
                    continue;
                tile.sprite = theme.Face(kind);
                var color = theme.PanelColor(kind);
                color.a = Mathf.SmoothStep(.14f, 1, progress);
                tile.color = color;
                var rect = tile.rectTransform;
                rect.sizeDelta = Vector2.one * (size * Mathf.Lerp(.77f, 1, progress));
                rect.anchoredPosition = new Vector2((i + .5f - block.Size.Width * .5f) * size, size * .49f);
            }
        }
    }
}
