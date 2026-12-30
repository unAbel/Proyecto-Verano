using ChainFall.Features.Puzzle.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace ChainFall.Features.Puzzle.Presentation
{
    public sealed class PuzzleEffectsView : MonoBehaviour
    {
        private enum EffectKind { Shard, Wave, Sweep, Attack }

        private struct Effect
        {
            public EffectKind Kind;
            public Vector2 Origin;
            public Vector2 Velocity;
            public Vector2 Extent;
            public Color Color;
            public double Start;
            public float Duration;
            public float Rotation;
            public bool Active;
        }

        [SerializeField] private PuzzleBoardView _board;
        [SerializeField] private RectTransform _layer;
        [SerializeField] private RectTransform _rivalTarget;
        [SerializeField] private RectTransform _comboDock;
        [SerializeField] private RectTransform _chainDock;
        [SerializeField] private Sprite _shard;
        [SerializeField] private Sprite _ring;
        [SerializeField] private Sprite _stroke;
        [SerializeField] private Sprite _attackShell;
        [SerializeField] private Font _font;
        [SerializeField, Range(12, 120)] private int _particleCapacity = 64;
        [SerializeField, Range(4, 16)] private int _attackCapacity = 10;

        private Effect[] _particles;
        private Image[] _images;
        private Effect[] _attacks;
        private Image[] _attackImages;
        private Text _combo;
        private Text _chain;
        private long _comboTick = -1;
        private long _chainTick = -1;
        private long _lastLaunchTick = -1;
        private int _launchPart;
        private double _shakeStart = double.NegativeInfinity;
        private float _shakeWeight;

        internal RectTransform CompetitiveTarget { get; set; }

        public void Initialize()
        {
            _particles = new Effect[_particleCapacity];
            _images = MakeImages("BoardSignal", _particleCapacity);
            _attacks = new Effect[_attackCapacity];
            _attackImages = MakeImages("AttackFlight", _attackCapacity);
            _combo = MakeReadout("ComboReadout", _comboDock, 31, TextAnchor.MiddleLeft);
            _chain = MakeReadout("ChainReadout", _chainDock, 35, TextAnchor.MiddleRight);
        }

        public void Clear()
        {
            for (var index = 0; index < _images.Length; index++)
                _images[index].enabled = false;
            for (var index = 0; index < _attackImages.Length; index++)
                _attackImages[index].enabled = false;
            System.Array.Clear(_particles, 0, _particles.Length);
            System.Array.Clear(_attacks, 0, _attacks.Length);
            _comboTick = _chainTick = _lastLaunchTick = -1;
            _combo.enabled = _chain.enabled = false;
            _shakeStart = double.NegativeInfinity;
            _board.MotionRoot.anchoredPosition = Vector2.zero;
        }

        public void Receive(PuzzleEvent signal, PuzzleTheme theme)
        {
            var point = new Vector2(signal.Position.ColumnIndex + .5f, signal.Position.RowIndex + 1.5f);
            switch (signal.Kind)
            {
                case PuzzleEventKind.RaiseAccepted:
                    for (var edge = 0; edge < 2; edge++)
                        Emit(EffectKind.Sweep, new Vector2(.22f + edge * 5.56f, 1.2f), Vector2.up * .85f,
                            new Vector2(.35f, .09f), theme.Accent, signal.Tick, theme.LandTicks);
                    break;
                case PuzzleEventKind.Stop:
                    for (var side = -1; side <= 1; side += 2)
                        Emit(EffectKind.Sweep, point + Vector2.right * (.12f * side), Vector2.up * .6f,
                            new Vector2(.09f, .37f), theme.Accent, signal.Tick, theme.ImpactTicks);
                    break;
                case PuzzleEventKind.AttackCancelled:
                    for (var side = -1; side <= 1; side += 2)
                        Emit(EffectKind.Sweep, point + Vector2.right * side, Vector2.left * side,
                            new Vector2(.12f, .7f), theme.Conversion, signal.Tick, theme.ImpactTicks, side * 28);
                    break;
                case PuzzleEventKind.IncomingAttack:
                    Emit(EffectKind.Sweep, new Vector2(point.x + (signal.Size.Width - 1) * .5f, 12.35f),
                        Vector2.down * .3f, new Vector2(signal.Size.Width, .10f), theme.Danger, signal.Tick, theme.PopTicks);
                    break;
                case PuzzleEventKind.ClearStarted:
                    Emit(EffectKind.Sweep, point + new Vector2(0, .36f), Vector2.zero, new Vector2(.89f, .08f),
                        theme.PanelColor(signal.Panel), signal.Tick, Mathf.Min(signal.DurationTicks, 12));
                    break;
                case PuzzleEventKind.Pop:
                    var pigment = theme.PanelColor(signal.Panel);
                    if (signal.Panel == PanelKind.Shock)
                        Emit(EffectKind.Wave, point, Vector2.zero, Vector2.one * 1.4f, pigment, signal.Tick, theme.PopTicks);
                    for (var index = 0; index < theme.ShardsPerPop; index++)
                    {
                        var angle = index * 2.39996f + (signal.EntityId % 13) * .25f;
                        var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        var speed = index % 2 == 0 ? .64f : .42f;
                        var size = index % 2 == 0 ? .23f : .14f;
                        Emit(EffectKind.Shard, point, direction * speed, new Vector2(size, size * 1.32f),
                            Color.Lerp(pigment, Color.white, index % 2 == 0 ? .22f : 0), signal.Tick,
                            theme.PopTicks, angle * Mathf.Rad2Deg);
                    }
                    Emit(EffectKind.Sweep, point, Vector2.zero, new Vector2(.79f, .14f), pigment, signal.Tick, 8);
                    break;
                case PuzzleEventKind.Land:
                    Emit(EffectKind.Sweep, point - Vector2.up * .45f, Vector2.zero, new Vector2(.63f, .08f),
                        theme.PanelColor(signal.Panel), signal.Tick, theme.LandTicks);
                    break;
                case PuzzleEventKind.Combo:
                    _combo.text = $"COMBO  {signal.PanelCount}";
                    _comboTick = signal.Tick;
                    Emit(EffectKind.Sweep, point, Vector2.up * .46f,
                        new Vector2(Mathf.Min(3, signal.PanelCount * .32f), .09f), theme.Accent, signal.Tick, theme.PopTicks);
                    break;
                case PuzzleEventKind.Chain:
                    _chain.text = $"CADENA  ×{signal.ChainDepth}";
                    _chainTick = signal.Tick;
                    var tier = Mathf.Clamp(signal.ChainDepth - 1, 1, 4);
                    for (int i = 0; i < tier; i++)
                        Emit(EffectKind.Wave, point, Vector2.up * (.2f * i),
                            new Vector2(1.5f + i * .28f, .62f + i * .24f), Color.Lerp(theme.Chain, theme.Accent, i * .21f),
                            signal.Tick + i * 3, theme.ImpactTicks);
                    break;
                case PuzzleEventKind.AttackConfirmed:
                    Launch(signal, point, theme);
                    break;
                case PuzzleEventKind.GarbageEntered:
                    Emit(EffectKind.Sweep, new Vector2(point.x + (signal.Size.Width - 1) * .5f, 12.91f),
                        Vector2.zero, new Vector2(signal.Size.Width, .085f), theme.Danger, signal.Tick, theme.ImpactTicks);
                    break;
                case PuzzleEventKind.GarbageImpact:
                    _shakeStart = signal.Tick;
                    _shakeWeight = Mathf.Clamp(.26f + signal.Size.Width * .095f + signal.Size.Height * .12f, 0, 1);
                    var foot = point + new Vector2((signal.Size.Width - 1) * .5f, -.45f);
                    Emit(EffectKind.Sweep, foot, Vector2.zero, new Vector2(signal.Size.Width * 1.08f, .16f),
                        theme.Danger, signal.Tick, theme.ImpactTicks * .52f);
                    Emit(EffectKind.Wave, foot, Vector2.zero, new Vector2(signal.Size.Width * 1.14f, .72f),
                        theme.Danger, signal.Tick, theme.ImpactTicks);
                    break;
                case PuzzleEventKind.GarbageUnlocked:
                    Emit(EffectKind.Wave, point + Vector2.right * ((signal.Size.Width - 1) * .5f), Vector2.zero,
                        new Vector2(signal.Size.Width, .74f), theme.LockAccent, signal.Tick, theme.ImpactTicks);
                    break;
                case PuzzleEventKind.PanelUnlocked:
                    Emit(EffectKind.Wave, point, Vector2.zero, new Vector2(.78f, .78f),
                        theme.LockAccent, signal.Tick, theme.ImpactTicks * .68f);
                    break;
                case PuzzleEventKind.GarbageConverted:
                    Emit(EffectKind.Sweep, point + Vector2.right * ((signal.Size.Width - 1) * .5f), Vector2.zero,
                        new Vector2(signal.Size.Width, .19f), theme.Conversion, signal.Tick, theme.ImpactTicks * .66f);
                    break;
            }
        }

        public void Render(double presentationTick, float rise, PuzzleTheme theme)
        {
            RenderActiveEffects(_particles, _images, presentationTick, rise, theme);
            RenderActiveEffects(_attacks, _attackImages, presentationTick, rise, theme);
            DrawReadout(_combo, _comboTick, presentationTick, theme.CalloutTicks, theme.Accent, theme);
            DrawReadout(_chain, _chainTick, presentationTick, theme.CalloutTicks * 1.24f, theme.Chain, theme);

            var age = (float)(presentationTick - _shakeStart) / theme.ImpactTicks;
            var offset = age >= 0 && age < 1
                ? new Vector2(Mathf.Sin(age * 31) * .48f, -Mathf.Sin(age * 21)) *
                    (theme.Decay.Evaluate(age) * _board.CellSize * theme.ImpactShakeCells * _shakeWeight)
                : Vector2.zero;
            if (_board.MotionRoot.anchoredPosition != offset)
                _board.MotionRoot.anchoredPosition = offset;
        }

        private void Launch(PuzzleEvent signal, Vector2 point, PuzzleTheme theme)
        {
            if (_lastLaunchTick != signal.Tick)
            {
                _lastLaunchTick = signal.Tick;
                _launchPart = 0;
            }
            var color = signal.Source == AttackSource.Chain ? theme.Chain : theme.Accent;
            var start = signal.Tick + _launchPart++ * theme.AttackPartStaggerTicks;
            ActivateEffect(_attacks, _attackImages, _attackShell, new Effect {
                Kind = EffectKind.Attack, Origin = point, Start = start, Duration = theme.AttackTicks,
                Extent = new Vector2(signal.Size.Width, signal.Size.Height) * .32f, Color = color, Active = true
            }, false);
        }

        private void RenderActiveEffects(Effect[] pool, Image[] images, double presentationTick, float rise, PuzzleTheme theme)
        {
            var size = _board.CellSize;
            for (var index = 0; index < pool.Length; index++)
            {
                ref var effect = ref pool[index];
                if (!effect.Active)
                    continue;
                var age = (float)(presentationTick - effect.Start) / effect.Duration;
                var image = images[index];
                if (age < 0)
                    continue;
                if (age >= 1)
                {
                    effect = default;
                    image.enabled = false;
                    continue;
                }

                var point = ToLayer(effect.Origin, rise, size);
                var color = effect.Color;
                var extent = effect.Extent;
                var angle = effect.Rotation;
                if (effect.Kind == EffectKind.Attack)
                {
                    var target = (Vector2)_layer.InverseTransformPoint(CompetitiveTarget ? CompetitiveTarget.position : _rivalTarget.position);
                    var travel = Mathf.SmoothStep(0, 1, age);
                    point = Vector2.LerpUnclamped(point, target, travel) +
                        Vector2.right * (Mathf.Sin(travel * Mathf.PI) * size * .59f);
                    extent *= Mathf.Lerp(1, .30f, travel);
                    color.a *= Mathf.Min(1, (1 - age) * 4);
                    angle = Mathf.Sin(travel * Mathf.PI) * -11;
                }
                else
                {
                    var ease = 1 - (1 - age) * (1 - age);
                    point += (effect.Velocity * ease + Vector2.down * (effect.Kind == EffectKind.Shard ? .43f * age * age : 0)) * size;
                    extent *= effect.Kind == EffectKind.Wave ? Mathf.Lerp(.27f, 1, ease)
                        : effect.Kind == EffectKind.Sweep ? Mathf.Lerp(.65f, 1.08f, ease) : 1 - age * .58f;
                    color.a *= theme.Decay.Evaluate(age) * (effect.Kind == EffectKind.Wave ? .68f : .86f);
                    if (effect.Kind == EffectKind.Shard)
                        angle += age * 86;
                }

                image.enabled = true;
                var rect = image.rectTransform;
                rect.anchoredPosition = point;
                rect.sizeDelta = extent * size;
                rect.localRotation = Quaternion.Euler(0, 0, angle);
                image.color = color;
            }
        }

        private static void DrawReadout(Text text, long start, double presentationTick, float duration, Color color, PuzzleTheme theme)
        {
            var age = (float)(presentationTick - start) / duration;
            text.enabled = start >= 0 && age >= 0 && age < 1;
            if (!text.enabled)
                return;
            text.rectTransform.localScale = Vector3.one * (1 + theme.Pulse.Evaluate(age) * .13f);
            color.a *= Mathf.Min(1, (1 - age) * 4);
            text.color = color;
        }

        private void Emit(EffectKind kind, Vector2 origin, Vector2 velocity, Vector2 extent, Color color,
            long tick, float duration, float angle = 0)
        {
            var sprite = kind == EffectKind.Wave ? _ring : kind == EffectKind.Sweep ? _stroke : _shard;
            ActivateEffect(_particles, _images, sprite, new Effect {
                Kind = kind, Origin = origin, Velocity = velocity, Color = color, Start = tick, Duration = Mathf.Max(1, duration),
                Extent = extent, Rotation = angle, Active = true
            }, kind is EffectKind.Shard or EffectKind.Sweep);
        }

        private static void ActivateEffect(Effect[] pool, Image[] images, Sprite sprite, Effect effect, bool decorative)
        {
            var oldest = 0;
            var selected = -1;
            for (var index = 0; index < pool.Length; index++)
            {
                if (!pool[index].Active)
                {
                    selected = index;
                    break;
                }
                if (pool[index].Start < pool[oldest].Start)
                    oldest = index;
            }
            if (selected < 0)
            {
                if (decorative)
                    return;
                selected = oldest;
            }
            pool[selected] = effect;
            images[selected].sprite = sprite;
            images[selected].type = effect.Kind == EffectKind.Attack ? Image.Type.Sliced : Image.Type.Simple;
            images[selected].enabled = false;
        }

        private Vector2 ToLayer(Vector2 cells, float rise, float size)
        {
            var boardPoint = _board.Bounds.rect.min + (cells + Vector2.up * rise) * size;
            return _layer.InverseTransformPoint(_board.Bounds.TransformPoint(boardPoint));
        }

        private Image[] MakeImages(string itemName, int count)
        {
            var images = new Image[count];
            for (var index = 0; index < count; index++)
            {
                var rect = MakeRect(itemName, _layer);
                var image = rect.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                image.enabled = false;
                images[index] = image;
            }
            return images;
        }

        private Text MakeReadout(string itemName, RectTransform dock, int size, TextAnchor alignment)
        {
            var rect = MakeRect(itemName, dock);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontStyle = FontStyle.Bold;
            text.fontSize = size;
            text.alignment = alignment;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            text.enabled = false;
            return text;
        }

        private static RectTransform MakeRect(string itemName, RectTransform parent)
        {
            var item = new GameObject(itemName, typeof(RectTransform));
            var rect = (RectTransform)item.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            return rect;
        }
    }
}
