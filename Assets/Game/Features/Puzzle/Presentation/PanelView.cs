using ChainFall.Features.Puzzle.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace ChainFall.Features.Puzzle.Presentation
{
    public sealed class PanelView : MonoBehaviour
    {
        [SerializeField] private RectTransform _rect;
        [SerializeField] private Image _face;
        [SerializeField] private Image _mark;

        private PanelKind _kind;
        private PanelPhase _phase;
        private long _phaseTick = -1;
        private double _landTime = double.NegativeInfinity;
        private Vector2 _swapOrigin;
        private Vector2 _lastCell;
        private long _lastInsertedRows;
        private bool _hasPose;
        private Text _shockBadge;
        private Text _lockBadge;
        private int _shownLockCount;

        public void ResetForReuse()
        {
            _kind = PanelKind.Empty;
            _phase = PanelPhase.Stable;
            _phaseTick = -1;
            _landTime = double.NegativeInfinity;
            _hasPose = false;
            _rect.localScale = Vector3.one;
        }

        public void NotifyLand(long tick) => _landTime = tick;

        public void Render(PanelSnapshot panel, BoardPosition position, long insertedRows, double time,
            float rise, float size, PuzzleTheme theme, float dangerStrength = 0)
        {
            var target = new Vector2(position.ColumnIndex, position.RowIndex);
            var center = target;
            var progress = Ratio(time, panel.StartTick, panel.EndTick);
            if (panel.Phase == PanelPhase.Swapping)
            {
                if (_phase != panel.Phase || _phaseTick != panel.StartTick || !_hasPose)
                    _swapOrigin = _hasPose
                        ? _lastCell + Vector2.up * (insertedRows - _lastInsertedRows)
                        : new Vector2(panel.From.ColumnIndex, panel.From.RowIndex);
                else if (insertedRows != _lastInsertedRows)
                    _swapOrigin.y += insertedRows - _lastInsertedRows;
                var swap = theme.Swap.Evaluate(progress);
                center = Vector2.LerpUnclamped(_swapOrigin, target, swap);
                var direction = panel.From.ColumnIndex < position.ColumnIndex ? 1 : -1;
                center.y += Mathf.Sin(swap * Mathf.PI) * theme.SwapArcCells * direction;
            }
            else if (panel.Phase == PanelPhase.Falling)
            {
                center.y = Mathf.LerpUnclamped(panel.From.RowIndex, target.y, theme.Fall.Evaluate(progress));
            }

            _hasPose = true;
            _lastCell = center;
            _lastInsertedRows = insertedRows;
            _phase = panel.Phase;
            _phaseTick = panel.StartTick;

            var scale = Vector3.one;
            if (panel.Phase is PanelPhase.Swapping or PanelPhase.Falling)
            {
                var stretch = Mathf.Sin(progress * Mathf.PI) * theme.Squash * .36f;
                if (panel.Phase == PanelPhase.Falling) stretch = -stretch;
                scale = new Vector3(1 + stretch, 1 - stretch, 1);
            }
            if (panel.Phase == PanelPhase.Hovering)
                center.y += theme.HoverLift * theme.Pulse.Evaluate(progress);
            var landAge = (float)(time - _landTime) / theme.LandTicks;
            if (landAge >= 0 && landAge < 1)
            {
                var squash = theme.Pulse.Evaluate(landAge) * theme.Squash;
                scale = new Vector3(1 + squash * .72f, 1 - squash, 1);
            }

            var color = theme.PanelColor(panel.Kind);
            var mark = theme.MarkColor(panel.Kind);
            if (panel.CarriesChain && panel.Phase is PanelPhase.Hovering or PanelPhase.Falling)
            {
                color = Color.Lerp(color, theme.Chain, theme.ChainHighlight * .30f);
                mark = Color.Lerp(mark, theme.Chain, theme.ChainHighlight);
            }
            if (panel.Phase == PanelPhase.Stable && dangerStrength > 0)
            {
                center += theme.DangerOffset(time, panel.Id, dangerStrength);
                color = Color.Lerp(color, theme.Danger, dangerStrength * .30f);
            }
            if (panel.Phase == PanelPhase.Clearing)
            {
                var wave = .35f + .65f * Mathf.Sin(progress * Mathf.PI);
                color = Color.Lerp(color, Color.white, wave * theme.ClearGlow);
                var contraction = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.76f, 1, progress));
                scale *= 1 + theme.Pulse.Evaluate(progress) * .065f - contraction * .22f;
            }
            var ticksSinceInsertion = time - panel.InsertionTick;
            if (panel.InsertionTick > 0 && ticksSinceInsertion < theme.PreviewPromotionTicks)
            {
                var promotion = Mathf.SmoothStep(0, 1, (float)ticksSinceInsertion / theme.PreviewPromotionTicks);
                color = Color.Lerp(PreviewColor(theme.PanelColor(panel.Kind), theme), color, promotion);
                mark = Color.Lerp(PreviewColor(theme.MarkColor(panel.Kind), theme), mark, promotion);
            }

            var visible = panel.Phase != PanelPhase.Popped;
            if (_face.enabled != visible)
            {
                _face.enabled = visible;
                _mark.enabled = visible;
            }
            Paint(panel.Kind, color, mark, center, scale, rise, size, theme);
            RenderBadges(panel.Kind, visible, panel.LockedClearBatches, mark, theme);
        }

        public void RenderPreview(PanelKind kind, int column, float rise, float size, PuzzleTheme theme)
        {
            var color = PreviewColor(theme.PanelColor(kind), theme);
            var mark = PreviewColor(theme.MarkColor(kind), theme);
            Paint(kind, color, mark, new Vector2(column, -1), Vector3.one, rise, size, theme);
            RenderBadges(kind, true, 0, mark, theme);
        }

        private void RenderBadges(PanelKind kind, bool visible, int lockCount, Color mark, PuzzleTheme theme)
        {
            if (visible && kind == PanelKind.Shock)
            {
                if (!_shockBadge)
                    _shockBadge = PieceBadge.Create(_rect, "ShockMark", Vector2.zero, Vector2.one, "!");
                _shockBadge.color = mark;
                _mark.enabled = false;
            }
            else if (visible)
                _mark.enabled = true;
            if (_shockBadge)
                _shockBadge.enabled = visible && kind == PanelKind.Shock;

            if (visible && lockCount > 0 && !_lockBadge)
                _lockBadge = PieceBadge.CreateLock(_rect, new Vector2(.48f, .04f), new Vector2(.98f, .61f), theme.LockAccent);
            if (_lockBadge)
            {
                _lockBadge.transform.parent.gameObject.SetActive(visible && lockCount > 0);
                if (_shownLockCount != lockCount)
                {
                    _shownLockCount = lockCount;
                    _lockBadge.text = lockCount.ToString();
                }
            }
        }

        private static Color PreviewColor(Color source, PuzzleTheme theme)
        {
            var color = source * theme.PreviewTint;
            color.a = source.a * theme.PreviewOpacity;
            return color;
        }

        private void Paint(PanelKind kind, Color color, Color mark, Vector2 cell, Vector3 scale,
            float rise, float size, PuzzleTheme theme)
        {
            if (_kind != kind)
            {
                _kind = kind;
                _face.sprite = theme.Face(kind);
                _mark.sprite = theme.Mark(kind);
            }
            if (_face.color != color)
                _face.color = color;
            if (_mark.color != mark)
                _mark.color = mark;
            var tile = Vector2.one * (size * theme.PanelFill);
            if (_rect.sizeDelta != tile)
            {
                _rect.sizeDelta = tile;
                _mark.rectTransform.sizeDelta = tile * theme.MarkSize;
            }
            var point = new Vector2(cell.x + .5f, cell.y + 1.5f + rise) * size;
            if (_rect.anchoredPosition != point)
                _rect.anchoredPosition = point;
            if (_rect.localScale != scale)
                _rect.localScale = scale;
        }

        internal static float Ratio(double now, long start, long end) =>
            Mathf.Clamp01((float)((now - start) / System.Math.Max(1, end - start)));
    }
}
