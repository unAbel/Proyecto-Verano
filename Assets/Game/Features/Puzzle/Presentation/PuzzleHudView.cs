using System;
using System.Collections.Generic;
using System.Text;
using ChainFall.Features.Puzzle.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace ChainFall.Features.Puzzle.Presentation
{
    public sealed class PuzzleHudView : MonoBehaviour
    {
        [SerializeField] private Text _wordmark;
        [SerializeField] private Text _score;
        [SerializeField] private Text _best;
        [SerializeField] private Text _pace;
        [SerializeField] private Text _rivalStatus;
        [SerializeField] private Text _incomingReadout;
        [SerializeField] private Text _outgoingReadout;
        [SerializeField] private Text _outgoingCaption;
        [SerializeField] private Text _status;
        [SerializeField] private Text _result;
        [SerializeField] private Text _saveMessage;
        [SerializeField] private Image _stopFill;
        [SerializeField] private Image _rivalCharge;
        [SerializeField] private Image[] _incomingShapes;
        [SerializeField] private Image[] _outgoingShapes;
        [SerializeField] private Button _raise;
        [SerializeField] private Image _raisePlate;
        [SerializeField] private CanvasGroup _pauseModal;
        [SerializeField] private CanvasGroup _defeatModal;
        [SerializeField] private RectTransform _pauseCard;
        [SerializeField] private RectTransform _defeatCard;
        [SerializeField, Min(.08f)] private float _raiseFeedbackSeconds = .20f;

        private readonly List<PuzzleEvent> _sent = new(8);
        private readonly List<PuzzleEvent> _prepared = new(8);
        private readonly StringBuilder _attackLabel = new(120);
        private long _shownScore;
        private long _shownBest;
        private int _shownDanger;
        private int _shownIncoming;
        private int _shownIncomingClock;
        private PressureMode? _shownPressureMode;
        private int _shownIncomingPower;
        private GarbageKind _shownIncomingType;
        private AttackWaitReason _shownWait;
        private AttackSource _shownIncomingSource;
        private IncomingAttackOrigin _shownIncomingOrigin;
        private int _shownIncomingDepth;
        private int _shownIncomingWidth;
        private int _shownIncomingHeight;
        private int _shownPace;
        private string _shownSave;
        private float _modalProgress;
        private PuzzleStatus _lastStatus;
        private long _lastSentTick;
        private long _lastPreparedTick;
        private long _lastCounterTick;
        private long _lastRaiseTick;
        private int _counterTicks;
        private bool _raiseAccepted;
        private Color _raiseTint;
        private int _outgoingRevision;
        private int _shownRevision = -1;
        private int _shownOutgoingKind;

        public void SetWordmark(string displayName)
        {
            if (!_wordmark)
                throw new InvalidOperationException("Puzzle HUD is missing its wordmark label.");
            _wordmark.text = displayName;
            _wordmark.fontStyle = FontStyle.BoldAndItalic;
            _score.fontStyle = _result.fontStyle = FontStyle.Bold;
            _best.color = new Color(1, .81f, .35f);
            _pace.color = new Color(.60f, .82f, 1);
        }

        public void ResetForRun()
        {
            _shownScore = _shownBest = -1;
            _shownPace = _shownIncoming = _shownIncomingClock = -1;
            _shownDanger = int.MinValue;
            _shownRevision = -1;
            _lastSentTick = _lastPreparedTick = _lastCounterTick = _lastRaiseTick = -1;
            _sent.Clear();
            _prepared.Clear();
            _lastStatus = PuzzleStatus.Playing;
            _pauseModal.gameObject.SetActive(false);
            _defeatModal.gameObject.SetActive(false);
            _saveMessage.gameObject.SetActive(!string.IsNullOrEmpty(_shownSave));
            if (_raiseTint.a == 0)
                _raiseTint = _raisePlate.color;
            _raisePlate.color = _raiseTint;
        }

        public void Receive(PuzzleEvent signal)
        {
            switch (signal.Kind)
            {
                case PuzzleEventKind.AttackPrepared:
                    AppendAttack(_prepared, ref _lastPreparedTick, signal);
                    break;
                case PuzzleEventKind.AttackConfirmed:
                    AppendAttack(_sent, ref _lastSentTick, signal);
                    break;
                case PuzzleEventKind.RivalDelayed:
                    if (_lastCounterTick != signal.Tick)
                        _counterTicks = 0;
                    _lastCounterTick = signal.Tick;
                    _counterTicks += signal.DurationTicks;
                    break;
                case PuzzleEventKind.RaiseAccepted:
                case PuzzleEventKind.RaiseBlocked:
                    _lastRaiseTick = signal.Tick;
                    _raiseAccepted = signal.Kind == PuzzleEventKind.RaiseAccepted;
                    break;
            }
        }

        public void RenderCompetition(IPuzzleReadView session, PuzzleTheme theme)
        {
            UpdateStackStatus(session, theme);
            _raise.interactable = session.Status == PuzzleStatus.Playing && !session.IsInDanger;
        }

        public void Render(IPuzzleReadView session, long best, string saveNotice, float frameSeconds, PuzzleTheme theme)
        {
            if (_shownScore != session.Score)
            {
                _shownScore = session.Score;
                _score.text = session.Score.ToString("N0");
            }
            if (_shownBest != best)
            {
                _shownBest = best;
                _best.text = best.ToString("N0");
            }
            if (_shownSave != saveNotice)
            {
                _shownSave = saveNotice;
                _saveMessage.text = saveNotice ?? string.Empty;
                _saveMessage.gameObject.SetActive(!string.IsNullOrEmpty(saveNotice));
            }

            var rate = Mathf.RoundToInt((float)(session.RiseSpeedRowsPerSecond * 100));
            if (_shownPace != rate)
            {
                _shownPace = rate;
                _pace.text = $"{rate / 100f:0.00} FILAS/S";
            }

            UpdatePressure(session, theme);
            UpdateStackStatus(session, theme);
            UpdateModal(session, best, frameSeconds, theme);
            _raise.interactable = session.Status == PuzzleStatus.Playing && !session.IsInDanger;
        }

        private void AppendAttack(List<PuzzleEvent> attacks, ref long lastTick, PuzzleEvent signal)
        {
            if (lastTick != signal.Tick)
                attacks.Clear();
            lastTick = signal.Tick;
            attacks.Add(signal);
            _outgoingRevision++;
        }

        private void UpdatePressure(IPuzzleReadView session, PuzzleTheme theme)
        {
            var tick = session.Tick;
            SetFill(_rivalCharge, (float)session.SurvivalPressureCharge);
            var counterVisible = _lastCounterTick >= 0 && tick - _lastCounterTick < theme.AttackReadoutTicks;
            var counterText = counterVisible ? _counterTicks : 0;
            if (_shownCounter != counterText || _shownPressureMode != session.ActivePressureMode)
            {
                _shownCounter = counterText;
                _shownPressureMode = session.ActivePressureMode;
                _rivalStatus.text = session.ActivePressureMode switch
                {
                    PressureMode.Automatic when counterVisible => $"PRESIÓN SIMULADA +{counterText / 60f:0.0}s",
                    PressureMode.Automatic => "PRESIÓN SIMULADA",
                    PressureMode.Scheduled => "PRESIÓN PROGRAMADA",
                    _ => "PRESIÓN INACTIVA"
                };
            }
            _rivalStatus.color = counterVisible ? theme.Accent : Color.white;

            var count = session.PendingAttackCount;
            if (count > 0)
            {
                var first = session.ReadPendingAttack(0);
                var clock = Mathf.Max(0, Mathf.CeilToInt((first.ReadyTick - tick) / 6f));
                var power = session.PendingAttackPower;
                var wait = session.NextAttackWaitReason;
                var depth = first.Source == AttackSource.Chain ? first.ChainDepth : first.PanelCount;
                if (count != _shownIncoming || clock != _shownIncomingClock || power != _shownIncomingPower ||
                    first.Size.Width != _shownIncomingWidth || first.Size.Height != _shownIncomingHeight ||
                    first.Size.Kind != _shownIncomingType || wait != _shownWait || first.Source != _shownIncomingSource ||
                    first.Origin != _shownIncomingOrigin || depth != _shownIncomingDepth)
                {
                    _shownIncoming = count;
                    _shownIncomingClock = clock;
                    _shownIncomingWidth = first.Size.Width;
                    _shownIncomingHeight = first.Size.Height;
                    _shownIncomingPower = power;
                    _shownIncomingType = first.Size.Kind;
                    _shownIncomingSource = first.Source;
                    _shownIncomingOrigin = first.Origin;
                    _shownIncomingDepth = depth;
                    _shownWait = wait;
                    var origin = first.Origin switch
                    {
                        IncomingAttackOrigin.Participant => "Versus",
                        IncomingAttackOrigin.SurvivalPressure => "Auto",
                        _ => "Guion"
                    };
                    var source = first.Source == AttackSource.Scheduled ? origin : $"{origin} {first.Source} ×{depth}";
                    var state = clock > 0 ? $"{clock / 10f:0.0}s" : WaitLabel(wait);
                    _incomingReadout.text = $"{source} · {first.Size.Kind} {first.Size.Width}×{first.Size.Height} · {power} c. · {state}";
                }
            }
            else if (_shownIncoming != 0)
            {
                _shownIncoming = 0;
                _incomingReadout.text = "EN ESPERA";
            }

            for (var index = 0; index < _incomingShapes.Length; index++)
            {
                var visible = index < count;
                var attack = visible ? session.ReadPendingAttack(index) : default;
                var color = theme.GarbageTint(attack.Size.Kind);
                color.a = visible && attack.ReadyTick <= tick ? 1 : .65f;
                DisplayShape(_incomingShapes[index], visible, attack.Size, color);
            }

            var sent = _lastSentTick >= 0 && tick - _lastSentTick < theme.AttackReadoutTicks;
            var prepared = _lastPreparedTick >= 0 && _lastPreparedTick > _lastSentTick &&
                tick - _lastPreparedTick < theme.AttackReadoutTicks;
            var kind = prepared ? 1 : sent ? 2 : 0;
            if (kind == _shownOutgoingKind && _shownRevision == _outgoingRevision)
                return;
            _shownOutgoingKind = kind;
            _shownRevision = _outgoingRevision;
            var attacks = kind == 1 ? _prepared : _sent;
            _outgoingCaption.text = kind == 1 ? "PREPARANDO" : kind == 2 ? "GENERADO" : "SALIENTE";
            _outgoingReadout.text = kind == 0 ? "—" : FormatAttack(attacks);
            for (var index = 0; index < _outgoingShapes.Length; index++)
            {
                var visible = kind != 0 && index < attacks.Count;
                var attack = visible ? attacks[index] : default;
                var color = attack.Size.Kind != GarbageKind.Normal ? theme.GarbageTint(attack.Size.Kind) :
                    attack.Source == AttackSource.Chain ? theme.Chain : theme.Accent;
                color.a = kind == 1 ? .67f : 1;
                DisplayShape(_outgoingShapes[index], visible, attack.Size, color);
            }
        }

        private static string WaitLabel(AttackWaitReason reason) => reason switch
        {
            AttackWaitReason.LandingGap => "separación",
            AttackWaitReason.Danger => "techo",
            AttackWaitReason.Resolving => "resolución",
            AttackWaitReason.Swap => "swap",
            AttackWaitReason.OccupiedEntry => "entrada ocupada",
            _ => "listo"
        };

        private int _shownCounter = -1;

        private string FormatAttack(List<PuzzleEvent> attacks)
        {
            _attackLabel.Clear();
            for (var i = 0; i < attacks.Count;)
            {
                var first = attacks[i];
                var startsGroup = i == 0 || first.Source != attacks[i - 1].Source ||
                    first.PanelCount != attacks[i - 1].PanelCount || first.ChainDepth != attacks[i - 1].ChainDepth;
                if (startsGroup)
                {
                    if (i > 0)
                        _attackLabel.Append("   /   ");
                    _attackLabel.Append(first.Source == AttackSource.Chain ? "×" : first.Source == AttackSource.Shock ? "!" : "C")
                        .Append(first.Source == AttackSource.Chain ? first.ChainDepth : first.PanelCount).Append("  ·  ");
                }
                else
                {
                    _attackLabel.Append(" + ");
                }

                var count = 1;
                while (i + count < attacks.Count && attacks[i + count].Source == first.Source &&
                       attacks[i + count].PanelCount == first.PanelCount && attacks[i + count].ChainDepth == first.ChainDepth && attacks[i + count].Size.Width == first.Size.Width &&
                       attacks[i + count].Size.Height == first.Size.Height && attacks[i + count].Size.Kind == first.Size.Kind)
                    count++;
                if (count > 1)
                    _attackLabel.Append(count).Append("·");
                _attackLabel.Append(first.Size.Width).Append('×').Append(first.Size.Height);
                if (first.Size.Kind != GarbageKind.Normal)
                    _attackLabel.Append(first.Size.Kind == GarbageKind.Metal ? " M" : " CH");
                i += count;
            }
            return _attackLabel.ToString();
        }

        private static void DisplayShape(Image icon, bool visible, GarbageSize size, Color color)
        {
            icon.enabled = visible;
            if (!visible)
                return;
            var unit = Mathf.Min(6f, 28f / size.Height);
            var extent = new Vector2(size.Width * unit, size.Height * unit);
            if (icon.rectTransform.sizeDelta != extent)
                icon.rectTransform.sizeDelta = extent;
            if (icon.color != color)
                icon.color = color;
        }

        private void UpdateStackStatus(IPuzzleReadView session, PuzzleTheme theme)
        {
            var danger = session.IsInDanger ? Mathf.CeilToInt((float)session.DangerSecondsRemaining * 10)
                : session.IsNearTop ? -1 : -2;
            var stopped = session.StopFraction > 0;
            var key = danger * 4 + (session.IsGraceProtected ? 1 : 0) + (stopped ? 2 : 0);
            if (key != _shownDanger)
            {
                _shownDanger = key;
                _status.text = danger >= 0 ? $"{(session.IsGraceProtected ? "PROTEGIDO" : "PELIGRO")}  {danger / 10f:0.0}s"
                    : danger == -1 ? "CERCA DEL TECHO" : stopped ? "ASCENSO EN PAUSA" : "PRÓXIMA FILA";
                _status.color = danger >= -1 ? theme.Danger : theme.Accent;
            }
            _stopFill.color = stopped ? theme.Chain : theme.Accent;
            SetFill(_stopFill, (float)session.StopFraction);
            var raiseAge = _lastRaiseTick < 0 ? 1 : (session.Tick - _lastRaiseTick) /
                (_raiseFeedbackSeconds * PuzzleConfig.TicksPerSecond);
            var feedback = raiseAge >= 1 ? 0 : theme.Decay.Evaluate(raiseAge) * .43f;
            _raisePlate.color = Color.Lerp(_raiseTint, _raiseAccepted ? Color.white : theme.Danger, feedback);
        }

        private static void SetFill(Image bar, float value)
        {
            value = Mathf.Clamp01(value);
            if (!Mathf.Approximately(bar.fillAmount, value))
                bar.fillAmount = value;
        }

        private void UpdateModal(IPuzzleReadView session, long best, float seconds, PuzzleTheme theme)
        {
            if (_lastStatus != session.Status)
            {
                _lastStatus = session.Status;
                _modalProgress = 0;
                _pauseModal.gameObject.SetActive(session.Status == PuzzleStatus.Paused);
                _defeatModal.gameObject.SetActive(session.Status == PuzzleStatus.GameOver);
                if (session.Status == PuzzleStatus.GameOver)
                {
                    var time = TimeSpan.FromSeconds(session.Tick / (double)PuzzleConfig.TicksPerSecond);
                    _result.text = $"{session.Score:N0}\n<size=30>RÉCORD  {best:N0}</size>\n" +
                        $"<size=23>{(int)time.TotalMinutes:00}:{time.Seconds:00}   ·   CADENA ×{session.BestChain}   ·   {session.ConvertedLayers} CAPAS</size>";
                }
            }

            if (session.Status == PuzzleStatus.Playing)
                return;
            _modalProgress = Mathf.Clamp01(_modalProgress + Mathf.Min(seconds, .05f) / theme.ModalSeconds);
            var eased = 1 - Mathf.Pow(1 - _modalProgress, 3);
            var modal = session.Status == PuzzleStatus.Paused ? _pauseModal : _defeatModal;
            var card = session.Status == PuzzleStatus.Paused ? _pauseCard : _defeatCard;
            modal.alpha = eased;
            card.localScale = Vector3.one * (Mathf.Lerp(.91f, 1, eased) +
                .025f * Mathf.Sin(_modalProgress * Mathf.PI));
        }
    }
}
