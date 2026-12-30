using System;
using ChainFall.Features.Puzzle.Domain;
using UnityEngine;

namespace ChainFall.Features.Puzzle.Presentation
{
    public sealed class PuzzleTheme : ScriptableObject
    {
        [SerializeField] private string _displayName;

        [Header("Menús y controles · sprites con bordes")]
        [SerializeField] private Sprite _controlKey;
        [SerializeField] private Sprite _interfacePlate;
        public Sprite ControlKey => _controlKey;
        public Sprite InterfacePlate => _interfacePlate;

        [Header("Panel art in Coral, Amber, Mint, Azure, Violet order")]
        [SerializeField] private Sprite[] _panelFaces;
        [SerializeField] private Sprite[] _panelMarks;
        [SerializeField] private Color[] _panelColors = {
            new(1f, .39f, .43f), new(1f, .74f, .27f), new(.34f, .91f, .67f),
            new(.33f, .74f, 1f), new(.70f, .52f, .99f)
        };
        [SerializeField] private Color[] _markColors = {
            new(1f, .97f, .94f), new(.19f, .10f, .05f), new(.04f, .22f, .19f),
            new(.05f, .17f, .28f), new(.99f, .96f, 1f)
        };
        [SerializeField] private Color _garbage = new(.47f, .45f, .67f);
        [SerializeField] private Color _conversion = new(.88f, .77f, 1f);
        [SerializeField] private Color _accent = new(.37f, .94f, .80f);
        [SerializeField] private Color _danger = new(1f, .43f, .40f);
        [SerializeField] private Color _chain = new(.73f, .59f, 1f);
        [Header("Experimental pieces")]
        [SerializeField] private Color _shock = new(.92f, .96f, 1f);
        [SerializeField] private Color _metalGarbage = new(.61f, .71f, .80f);
        [SerializeField] private Color _chainedGarbage = new(.54f, .29f, .58f);
        [SerializeField] private Color _lockAccent = new(1f, .77f, .34f);
        [Header("Preview")]
        [SerializeField, ColorUsage(false)] private Color _previewTint = new(.53f, .61f, .76f);
        [SerializeField, Range(0, 1)] private float _previewOpacity = .65f;
        [SerializeField, Min(.01f)] private float _previewPromotionSeconds = .08f;
        [Header("Motion")]
        [SerializeField] private AnimationCurve _swap = AnimationCurve.EaseInOut(0, 0, 1, 1);
        [SerializeField, Range(0, .15f)] private float _swapArcCells = .043f;
        [SerializeField] private AnimationCurve _fall = AnimationCurve.Linear(0, 0, 1, 1);
        [SerializeField] private AnimationCurve _pulse = new(
            new Keyframe(0, 0), new Keyframe(.22f, 1), new Keyframe(.58f, .27f), new Keyframe(1, 0));
        [SerializeField] private AnimationCurve _decay = AnimationCurve.EaseInOut(0, 1, 1, 0);
        [SerializeField, Range(0, .2f)] private float _hoverLift = .045f;
        [SerializeField, Range(0, .3f)] private float _squash = .12f;
        [SerializeField, Min(.02f)] private float _landSeconds = .13f;
        [SerializeField, Range(.5f, 1f)] private float _panelFill = .99f;
        [SerializeField, Range(.4f, 1f)] private float _markSize = .83f;
        [SerializeField, Range(0, 1)] private float _clearGlow = .45f;
        [SerializeField, Min(.05f)] private float _popSeconds = .30f;
        [SerializeField, Min(.08f)] private float _impactSeconds = .44f;
        [SerializeField, Min(.1f)] private float _attackSeconds = .46f;
        [SerializeField, Min(.1f)] private float _calloutSeconds = .95f;
        [SerializeField, Min(.05f)] private float _modalSeconds = .24f;
        [SerializeField, Min(.15f)] private float _dangerPulseSeconds = .62f;
        [SerializeField, Range(0, .15f)] private float _impactShakeCells = .041f;
        [SerializeField, Range(1, 8)] private int _shardsPerPop = 4;

        [Header("Danger and competition motion")]
        [SerializeField, Range(0, .15f)] private float _warningLiftCells = .062f;
        [SerializeField, Range(0, .18f)] private float _criticalLiftCells = .097f;
        [SerializeField, Range(0, .08f)] private float _criticalShakeCells = .031f;
        [SerializeField, Range(.04f, .32f)] private float _garbageSquash = .16f;
        [SerializeField, Min(.06f)] private float _garbageSettleSeconds = .18f;
        [SerializeField, Min(.12f)] private float _attackReadoutSeconds = 2.10f;
        [SerializeField, Min(0)] private float _attackPartStaggerSeconds = .065f;
        [SerializeField, Range(0, 1)] private float _chainHighlight = .35f;

        public Vector2 DangerOffset(double time, int identity, float strength)
        {
            if (strength <= 0)
                return Vector2.zero;
            var pulse = (float)(time % DangerPulseTicks) / DangerPulseTicks + (identity % 7) * .041f;
            var bounce = Mathf.Pow(Mathf.Max(0, Mathf.Sin(pulse * 2 * Mathf.PI)), 2);
            var critical = Mathf.Max(0, strength - .48f) / .52f;
            var lift = Mathf.Lerp(_warningLiftCells * strength, _criticalLiftCells, critical) * bounce;
            var shake = Mathf.Sin(pulse * 8 * Mathf.PI) * Mathf.Clamp01(critical) * _criticalShakeCells;
            return new Vector2(shake, lift);
        }

        public float GarbageSquash => _garbageSquash;
        public float GarbageLandTicks => _garbageSettleSeconds * PuzzleConfig.TicksPerSecond;
        public float AttackReadoutTicks => _attackReadoutSeconds * PuzzleConfig.TicksPerSecond;
        public float AttackPartStaggerTicks => _attackPartStaggerSeconds * PuzzleConfig.TicksPerSecond;
        public float ChainHighlight => _chainHighlight;

        public string DisplayName => _displayName;

        public void ValidateForPlay()
        {
            if (!_controlKey || !_interfacePlate)
                throw new InvalidOperationException("Missing interface art.");
            if (string.IsNullOrWhiteSpace(_displayName))
                throw new InvalidOperationException("Puzzle theme requires a display name.");
            if (_panelFaces?.Length != PanelKinds.PlayableCount || _panelMarks?.Length != PanelKinds.PlayableCount ||
                _panelColors?.Length != PanelKinds.PlayableCount || _markColors?.Length != PanelKinds.PlayableCount)
                throw new InvalidOperationException("Puzzle theme requires one face, mark and color pair per panel kind.");

            for (var index = 0; index < PanelKinds.PlayableCount; index++)
                if (!_panelFaces[index] || !_panelMarks[index])
                    throw new InvalidOperationException($"Missing puzzle art for {PanelKinds.FromPlayableIndex(index)}.");
        }

        public Sprite Face(PanelKind kind) => _panelFaces[PanelKinds.PlayableIndex(kind == PanelKind.Shock ? PanelKind.Azure : kind)];
        public Sprite Mark(PanelKind kind) => kind == PanelKind.Shock ? null : _panelMarks[PanelKinds.PlayableIndex(kind)];
        public Color PanelColor(PanelKind kind) => kind == PanelKind.Shock ? _shock : _panelColors[PanelKinds.PlayableIndex(kind)];
        public Color MarkColor(PanelKind kind) => kind == PanelKind.Shock ? new Color(.10f, .18f, .31f) : _markColors[PanelKinds.PlayableIndex(kind)];
        public Color LockAccent => _lockAccent;
        public Color GarbageTint(GarbageKind kind) => kind switch
        {
            GarbageKind.Metal => _metalGarbage,
            GarbageKind.Chained => _chainedGarbage,
            _ => _garbage
        };
        public Color PreviewTint => _previewTint;
        public float PreviewOpacity => _previewOpacity;
        public float PreviewPromotionTicks => _previewPromotionSeconds * PuzzleConfig.TicksPerSecond;
        public Color Garbage => _garbage;
        public Color Conversion => _conversion;
        public Color Accent => _accent;
        public Color Danger => _danger;
        public Color Chain => _chain;
        public AnimationCurve Swap => _swap;
        public float SwapArcCells => _swapArcCells;
        public AnimationCurve Fall => _fall;
        public AnimationCurve Pulse => _pulse;
        public AnimationCurve Decay => _decay;
        public float HoverLift => _hoverLift;
        public float Squash => _squash;
        public float LandTicks => _landSeconds * PuzzleConfig.TicksPerSecond;
        public float PanelFill => _panelFill;
        public float MarkSize => _markSize;
        public float ClearGlow => _clearGlow;
        public float PopTicks => _popSeconds * PuzzleConfig.TicksPerSecond;
        public float ImpactTicks => _impactSeconds * PuzzleConfig.TicksPerSecond;
        public float AttackTicks => _attackSeconds * PuzzleConfig.TicksPerSecond;
        public float CalloutTicks => _calloutSeconds * PuzzleConfig.TicksPerSecond;
        public float ModalSeconds => _modalSeconds;
        public float DangerPulseTicks => _dangerPulseSeconds * PuzzleConfig.TicksPerSecond;
        public float ImpactShakeCells => _impactShakeCells;
        public int ShardsPerPop => _shardsPerPop;
    }
}
