using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using ChainFall.Features.Puzzle.Authoring;
using ChainFall.Features.Puzzle.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace ChainFall.Features.Puzzle.Presentation
{
    internal sealed class GameplayLabView
    {
        private static readonly Color Backdrop = new(.035f, .064f, .11f, .99f);
        private static readonly Color Control = new(.13f, .22f, .34f);
        private static readonly Color Accent = new(.25f, .75f, .69f);
        private readonly RectTransform _modal;
        private readonly RectTransform _scroll;
        private readonly Text _status;
        private readonly Text _mode;
        private readonly Text _activity;
        private readonly Queue<string> _recent = new(8);
        private readonly Font _font;
        private readonly PuzzleTheme _theme;
        private readonly Func<GameplayLabDraft> _defaults;
        private readonly Func<GameplayLabDraft, string> _apply;
        private readonly GameplayScenarioConfigAsset[] _scenarios;
        private readonly List<Func<string>> _readFields = new();
        private RectTransform _content;
        private readonly Image[] _tabs = new Image[3];
        private int _section;
        private int _scenarioIndex = -1;
        private BoardBrush _brush;
        private PanelKind _lockedKind = PanelKind.Coral;
        private int _garbageWidth = 3;
        private int _garbageHeight = 1;
        private GameplayLabDraft _draft;

        public GameplayLabView(RectTransform safeArea, PuzzleTheme theme, GameplayScenarioConfigAsset[] scenarios,
            Func<GameplayLabDraft> defaults, Func<GameplayLabDraft, string> apply,
            Action open, Action close, Action useNormal)
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!_font)
                throw new InvalidOperationException("Gameplay Lab requires Unity's LegacyRuntime.ttf.");
            _theme = theme;
            _scenarios = scenarios;
            _defaults = defaults;
            _apply = apply;

            var launch = MakeButton(safeArea, "Gameplay Lab", open);
            Place(launch, .70f, .903f, .985f, .94f);
            _mode = launch.GetComponentInChildren<Text>();
            var history = MakeButton(safeArea, "Activity", ToggleActivity);
            Place(history, .015f, .903f, .205f, .94f);
            _activity = Label(safeArea, "", 24);
            Place(_activity.rectTransform, .03f, .52f, .97f, .82f);
            _activity.alignment = TextAnchor.UpperLeft;
            _activity.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
            _activity.gameObject.SetActive(false);

            _modal = Rect(safeArea, "GameplayLabModal");
            Place(_modal, 0, 0, 1, 1);
            _modal.gameObject.AddComponent<Image>().color = Backdrop;
            var title = Label(_modal, "Gameplay Lab", 37);
            Place(title.rectTransform, .04f, .93f, .71f, .995f);
            Place(MakeButton(_modal, "Close", () =>
            {
                ReadInputs();
                close();
            }), .75f, .945f, .96f, .99f);
            var tabs = Rect(_modal, "Tabs");
            Place(tabs, .04f, .875f, .96f, .935f);
            Horizontal(tabs);
            var titles = new[] { "Gameplay", "Survival Pressure", "Scenario" };
            for (var index = 0; index < titles.Length; index++)
            {
                var section = index;
                _tabs[index] = MakeButton(tabs, titles[index], () =>
                {
                    if (!ReadInputs())
                        return;
                    _section = section;
                    RebuildSection();
                }).GetComponent<Image>();
            }
            _scroll = Rect(_modal, "LabScroll");
            Place(_scroll, .04f, .12f, .96f, .86f);
            _status = Label(_modal, "", 22);
            Place(_status.rectTransform, .04f, .074f, .96f, .118f);
            _status.color = new Color(1, .76f, .47f);
            var actions = Rect(_modal, "Actions");
            Place(actions, .04f, .012f, .96f, .068f);
            Horizontal(actions);
            MakeButton(actions, "Restore Defaults", () => ReplaceDraft(_defaults()));
            MakeButton(actions, "Normal", useNormal);
            var applyButton = MakeButton(actions, "Apply & Restart", Apply);
            applyButton.GetComponent<Image>().color = new Color(.16f, .45f, .43f);
            _modal.gameObject.SetActive(false);
        }

        private void ToggleActivity()
        {
            _activity.gameObject.SetActive(!_activity.gameObject.activeSelf);
            if (_activity.gameObject.activeSelf)
                RenderActivity();
        }

        public void ResetActivity(bool experimental)
        {
            _recent.Clear();
            _activity.text = "";
            _mode.text = experimental ? "Gameplay Lab · LAB" : "Gameplay Lab · NORMAL";
        }

        public void Receive(PuzzleEvent signal)
        {
            var message = signal.Kind switch
            {
                PuzzleEventKind.ClearCommitted => $"Match · {signal.PanelCount} paneles",
                PuzzleEventKind.Combo => $"Combo ×{signal.PanelCount}",
                PuzzleEventKind.Chain => $"Chain ×{signal.ChainDepth}",
                PuzzleEventKind.Stop => $"Stop Time · {signal.DurationTicks / 60f:0.00} s",
                PuzzleEventKind.AttackPrepared => $"Preparado · {AttackLabel(signal)}",
                PuzzleEventKind.AttackConfirmed => $"Generado · {AttackLabel(signal)}",
                PuzzleEventKind.AttackTransferred => $"Transferido · {AttackLabel(signal)}",
                PuzzleEventKind.AttackCancelled => $"Cancelado · {signal.Power} celdas",
                PuzzleEventKind.AttackExcess when signal.Power > 0 => $"Excedente · {signal.Power} celdas",
                PuzzleEventKind.RivalDelayed => $"Survival Pressure +{signal.DurationTicks / 60f:0.00} s",
                PuzzleEventKind.IncomingAttack => $"Aviso · {AttackLabel(signal)}",
                PuzzleEventKind.GarbageEntered => $"Entrada · {signal.Size.Kind} {signal.Size.Width}×{signal.Size.Height}",
                PuzzleEventKind.GarbageImpact => $"Aterrizaje · {signal.Size.Kind} {signal.Size.Width}×{signal.Size.Height}",
                PuzzleEventKind.GarbageUnlocked => "Chained Garbage → Normal",
                PuzzleEventKind.PanelUnlocked => $"Locked Panel abierto · {signal.Panel}",
                PuzzleEventKind.GarbageConverted => $"Conversión {signal.Size.Kind} · {signal.Size.Width} paneles revelados",
                PuzzleEventKind.Danger => "Danger · cerca del techo",
                PuzzleEventKind.Defeat => "Top-out",
                _ => null
            };
            if (message == null)
                return;
            if (_recent.Count == 8)
                _recent.Dequeue();
            _recent.Enqueue(message);
            if (_activity.gameObject.activeSelf)
                RenderActivity();
        }

        private void RenderActivity() => _activity.text = string.Join("\n", _recent.Reverse());

        private static string AttackLabel(PuzzleEvent signal) =>
            $"{signal.Source} · {signal.Size.Kind} {signal.Size.Width}×{signal.Size.Height} · {signal.Power} celdas";

        public bool IsOpen => _modal.gameObject.activeSelf;
        public void Show(GameplayLabDraft draft)
        {
            _modal.SetAsLastSibling();
            _modal.gameObject.SetActive(true);
            if (_draft == null)
                ReplaceDraft(draft);
        }

        public void Hide() => _modal.gameObject.SetActive(false);

        private void ReplaceDraft(GameplayLabDraft draft)
        {
            _draft = draft;
            _scenarioIndex = -1;
            RebuildSection();
        }

        private void Apply()
        {
            if (!ReadInputs())
                return;
            var error = _apply(_draft);
            if (!string.IsNullOrEmpty(error))
                _status.text = error;
        }

        private bool ReadInputs()
        {
            if (_draft == null)
                return true;
            foreach (var field in _readFields)
            {
                var error = field();
                if (error == null)
                    continue;
                _status.text = error;
                return false;
            }
            _status.text = "";
            return true;
        }

        private void RebuildSection()
        {
            for (var i = 0; i < _tabs.Length; i++)
                _tabs[i].color = i == _section ? new Color(.04f, .44f, .42f) : Control;
            _readFields.Clear();
            _status.text = "";
            var existing = _scroll.GetComponent<ScrollRect>();
            if (!existing)
            {
                existing = _scroll.gameObject.AddComponent<ScrollRect>();
                var viewport = Rect(_scroll, "Viewport");
                Place(viewport, 0, 0, 1, 1);
                viewport.gameObject.AddComponent<Image>().color = Backdrop;
                viewport.gameObject.AddComponent<RectMask2D>();
                existing.viewport = viewport;
                existing.horizontal = false;
                existing.movementType = ScrollRect.MovementType.Clamped;
                existing.scrollSensitivity = 38;
            }
            if (_content)
            {
                _content.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_content.gameObject);
            }
            _content = Rect(existing.viewport, "Content");
            _content.anchorMin = new Vector2(0, 1);
            _content.anchorMax = Vector2.one;
            _content.pivot = new Vector2(.5f, 1);
            _content.sizeDelta = Vector2.zero;
            var layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 7;
            layout.padding = new RectOffset(4, 4, 2, 16);
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            existing.content = _content;

            if (_section == 0)
            {
                Heading("Reglas y opciones experimentales");
                AddFields(_draft.Puzzle.Rules);
                Heading("Ritmo, resolución y puntuación");
                AddFields(_draft.Puzzle);
            }
            else if (_section == 1)
            {
                Cycle("Mode", () => _draft.Pressure.Mode.ToString(), () =>
                {
                    _draft.Pressure.Mode = (PressureMode)(((int)_draft.Pressure.Mode + 1) % 3);
                    RebuildSection();
                });
                if (_draft.Pressure.Mode == PressureMode.Automatic)
                    AddFields(_draft.Pressure, nameof(PressureTuning.UseIndependentPressureSeed),
                        nameof(PressureTuning.PressureSeed));
                else
                    Heading(_draft.Pressure.Mode == PressureMode.Scheduled
                        ? "Edita los avisos y la geometría en Scenario." : "Las emisiones automáticas están desactivadas.");
                if (_draft.Pressure.Mode == PressureMode.Automatic)
                    AddFieldGroup(_draft.Pressure, excluded: new[] { nameof(PressureTuning.Mode) },
                        excludeSeed: true);
            }
            else
            {
                AddScenario();
            }
            existing.verticalNormalizedPosition = 1;
        }

        private void AddScenario()
        {
            if (_scenarios.Length > 0)
            {
                var selector = Row();
                MakeButton(selector, "‹", () => SelectScenario(-1));
                Label(selector, _scenarioIndex >= 0 ? _scenarios[_scenarioIndex].name : "Personalizado", 24);
                MakeButton(selector, "›", () => SelectScenario(1));
                if (_scenarioIndex >= 0)
                    Heading(_scenarios[_scenarioIndex].Instructions, 90);
            }
            AddFields(_draft.Scenario, nameof(ScenarioSetup.BoardSeed), nameof(ScenarioSetup.UseCustomBoard));
            AddInput("Preview · 6 códigos", _draft.Scenario.Preview, raw => { _draft.Scenario.Preview = raw.Trim().ToUpperInvariant(); return null; });
            AddInput("GeneratedRows · separa por /", string.Join("/", _draft.Scenario.GeneratedRows), raw =>
            {
                _draft.Scenario.GeneratedRows = string.IsNullOrWhiteSpace(raw)
                    ? Array.Empty<string>() : raw.Trim().ToUpperInvariant().Split('/');
                return null;
            });
            if (_draft.Pressure.Mode == PressureMode.Scheduled)
                AddScheduledVolleys();
            AddBoard();
        }

        private void AddScheduledVolleys()
        {
            Heading("Oleadas [aviso s, espera s, fuente, cantidad, ancho, alto, tipo]. Separa con /.", 67);
            var text = string.Join("/", _draft.Scenario.Volleys.Select(item => FormattableString.Invariant(
                $"{item.AtSeconds},{item.WarningSeconds},{item.Source},{item.Count},{item.Width},{item.Height},{item.Kind}")));
            AddInput("Volleys", text, raw =>
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    _draft.Scenario.Volleys = Array.Empty<ScheduledVolley>();
                    return null;
                }
                var entries = raw.Split('/');
                var values = new ScheduledVolley[entries.Length];
                for (var index = 0; index < entries.Length; index++)
                {
                    var fields = entries[index].Split(',');
                    if (fields.Length != 7 ||
                        !double.TryParse(fields[0], NumberStyles.Float, CultureInfo.InvariantCulture, out values[index].AtSeconds) ||
                        !double.TryParse(fields[1], NumberStyles.Float, CultureInfo.InvariantCulture, out values[index].WarningSeconds) ||
                        !Enum.TryParse(fields[2], true, out values[index].Source) ||
                        !int.TryParse(fields[3], out values[index].Count) ||
                        !int.TryParse(fields[4], out values[index].Width) ||
                        !int.TryParse(fields[5], out values[index].Height) ||
                        !Enum.TryParse(fields[6], true, out values[index].Kind))
                        return $"Volleys[{index + 1}]: revisa los siete valores.";
                }
                _draft.Scenario.Volleys = values;
                return null;
            });
        }

        private void SelectScenario(int delta)
        {
            if (!ReadInputs())
                return;
            var nextIndex = _scenarioIndex < 0 ? (delta > 0 ? 0 : _scenarios.Length - 1) :
                (_scenarioIndex + delta + _scenarios.Length) % _scenarios.Length;
            var candidate = _draft.Copy();
            try
            {
                _scenarios[nextIndex].Populate(candidate);
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException)
            {
                _status.text = error.Message;
                return;
            }
            _draft = candidate;
            _scenarioIndex = nextIndex;
            RebuildSection();
        }

        private void AddBoard()
        {
            Heading("Board Editor · fila 12 arriba. Toca para colocar. Empty borra el rectángulo completo.", 68);
            var tools = Row();
            var brush = MakeButton(tools, _brush.ToString(), null);
            brush.GetComponent<Button>().onClick.AddListener(() =>
            {
                _brush = (BoardBrush)(((int)_brush + 1) % 11);
                brush.GetComponentInChildren<Text>().text = _brush.ToString();
            });
            var locked = MakeButton(tools, $"Locked: {_lockedKind}", null);
            locked.GetComponent<Button>().onClick.AddListener(() =>
            {
                _lockedKind = PanelKinds.FromPlayableIndex(((int)_lockedKind) % PanelKinds.PlayableCount);
                locked.GetComponentInChildren<Text>().text = $"Locked: {_lockedKind}";
            });

            AddInput("Garbage · ancho", _garbageWidth.ToString(), raw => ParseDimension(raw, out _garbageWidth, 6));
            AddInput("Garbage · alto", _garbageHeight.ToString(), raw => ParseDimension(raw, out _garbageHeight, 12));

            var editor = new ScenarioBoardEditor(_draft.Scenario);
            var labels = new Text[PuzzleConfig.ColumnCount, PuzzleConfig.RowCount];
            var cells = new Image[PuzzleConfig.ColumnCount, PuzzleConfig.RowCount];
            var columns = Row(31);
            Label(columns, " ", 19);
            for (var column = 0; column < PuzzleConfig.ColumnCount; column++)
                Label(columns, ((char)('A' + column)).ToString(), 19).alignment = TextAnchor.MiddleCenter;
            for (var row = PuzzleConfig.RowCount - 1; row >= 0; row--)
            {
                var currentRow = row;
                var line = Row(51);
                Label(line, (row + 1).ToString(), 19).alignment = TextAnchor.MiddleCenter;
                for (var column = 0; column < PuzzleConfig.ColumnCount; column++)
                {
                    var currentColumn = column;
                    var cell = MakeButton(line, "", () =>
                    {
                        if (!ReadInputs())
                            return;
                        if (!editor.TryPaint(currentColumn, currentRow, _brush, _lockedKind,
                                _garbageWidth, _garbageHeight, out var error))
                        {
                            _status.text = error;
                            return;
                        }
                        RefreshBoard(editor, labels, cells);
                    });
                    labels[column, row] = cell.GetComponentInChildren<Text>();
                    cells[column, row] = cell.GetComponent<Image>();
                }
            }
            RefreshBoard(editor, labels, cells);
        }

        private void RefreshBoard(ScenarioBoardEditor editor, Text[,] labels, Image[,] cells)
        {
            for (var row = 0; row < PuzzleConfig.RowCount; row++)
            for (var column = 0; column < PuzzleConfig.ColumnCount; column++)
            {
                var symbol = editor.ReadCell(column, row);
                labels[column, row].text = symbol;
                cells[column, row].color = symbol switch
                {
                    "MT" => _theme.GarbageTint(GarbageKind.Metal),
                    "CH" => _theme.GarbageTint(GarbageKind.Chained),
                    "G" => _theme.GarbageTint(GarbageKind.Normal),
                    "." => Control,
                    _ => Color.Lerp(Control, _theme.PanelColor(symbol[0] switch
                    {
                        'C' => PanelKind.Coral, 'A' => PanelKind.Amber, 'M' => PanelKind.Mint,
                        'Z' => PanelKind.Azure, 'V' => PanelKind.Violet, _ => PanelKind.Shock
                    }), .55f)
                };
            }
        }

        private static string ParseDimension(string raw, out int result, int max) =>
            int.TryParse(raw, out result) && result >= 1 && result <= max ? null : $"Dimensión esperada: 1–{max}.";

        private void AddFields(object target, params string[] only) =>
            AddFieldGroup(target, only.Length == 0 ? null : only, null, false);

        private void AddFieldGroup(object target, string[] only = null, string[] excluded = null, bool excludeSeed = false)
        {
            foreach (var field in target.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if ((only != null && !only.Contains(field.Name)) || (excluded?.Contains(field.Name) ?? false) ||
                    (excludeSeed && field.Name is nameof(PressureTuning.UseIndependentPressureSeed) or nameof(PressureTuning.PressureSeed)))
                    continue;
                if (field.FieldType == typeof(bool))
                {
                    var state = (bool)field.GetValue(target);
                    var row = Row();
                    Label(row, field.Name, 23);
                    var text = MakeButton(row, state ? "ON" : "OFF", null).GetComponent<Button>();
                    text.onClick.AddListener(() =>
                    {
                        var next = !(bool)field.GetValue(target);
                        field.SetValue(target, next);
                        text.GetComponentInChildren<Text>().text = next ? "ON" : "OFF";
                    });
                    continue;
                }
                if (field.FieldType != typeof(int) && field.FieldType != typeof(double))
                    continue;

                var caption = field.Name.EndsWith("RowsPerSecond") ? $"{field.Name} · filas/s" :
                    field.Name.EndsWith("Seconds") ? $"{field.Name} · s" :
                    field.Name.Contains("Ticks") ? $"{field.Name} · ticks" :
                    field.Name.EndsWith("Percent") ? $"{field.Name} · %" : field.Name;
                AddInput(caption, Convert.ToString(field.GetValue(target), CultureInfo.InvariantCulture), raw =>
                {
                    if (field.FieldType == typeof(int) && int.TryParse(raw, NumberStyles.Integer,
                            CultureInfo.InvariantCulture, out var integer))
                        field.SetValue(target, integer);
                    else if (field.FieldType == typeof(double) && double.TryParse(raw.Replace(',', '.'), NumberStyles.Float,
                                 CultureInfo.InvariantCulture, out var value) && !double.IsNaN(value) && !double.IsInfinity(value))
                        field.SetValue(target, value);
                    else
                        return $"{field.Name}: introduce un valor numérico válido.";
                    return null;
                });
            }
        }

        private void Cycle(string caption, Func<string> state, Action next)
        {
            var row = Row();
            Label(row, caption, 24);
            MakeButton(row, state(), () => { if (ReadInputs()) next(); });
        }

        private void AddInput(string caption, string value, Func<string, string> apply)
        {
            var row = Row();
            var label = Label(row, caption, 23);
            label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 2;
            var root = Rect(row, "Input");
            root.gameObject.AddComponent<Image>().color = Control;
            var text = Label(root, "", 24);
            text.supportRichText = false;
            Place(text.rectTransform, .04f, .03f, .97f, .97f);
            var input = root.gameObject.AddComponent<InputField>();
            input.textComponent = text;
            input.text = value;
            _readFields.Add(() => apply(input.text));
        }

        private void Heading(string text, float height = 51)
        {
            var label = Label(_content, text, 24);
            label.color = Accent;
            label.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        }

        private RectTransform Row(float height = 52)
        {
            var row = Rect(_content, "Row");
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            Horizontal(row);
            return row;
        }

        private static void Horizontal(RectTransform parent)
        {
            var group = parent.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = 5;
            group.childForceExpandWidth = true;
            group.childControlWidth = true;
            group.childControlHeight = true;
        }

        private RectTransform MakeButton(RectTransform parent, string caption, Action click)
        {
            var root = Rect(parent, "Button");
            var button = root.gameObject.AddComponent<Button>();
            var image = root.gameObject.AddComponent<Image>();
            image.sprite = _theme.ControlKey;
            image.type = Image.Type.Sliced;
            image.color = Control;
            button.targetGraphic = image;
            var text = Label(root, caption, 23);
            text.alignment = TextAnchor.MiddleCenter;
            Place(text.rectTransform, .02f, .02f, .98f, .98f);
            if (click != null)
                button.onClick.AddListener(() => click());
            return root;
        }

        private Text Label(RectTransform parent, string value, int size)
        {
            var text = Rect(parent, "Label").gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 16;
            text.resizeTextMaxSize = size;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleLeft;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform Rect(RectTransform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Place(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
