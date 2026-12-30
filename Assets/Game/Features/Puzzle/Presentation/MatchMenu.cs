using System;
using ChainFall.Features.Puzzle.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace ChainFall.Features.Puzzle.Presentation
{
    internal sealed class MatchMenu
    {
        private static readonly Color Ink = new(.045f, .077f, .14f, .99f);
        private static readonly Color Mint = new(.33f, .92f, .77f);
        private readonly PuzzleTheme _theme;
        private readonly PuzzleAudio _audio;
        private readonly Text _context;
        private readonly Font _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        private readonly RectTransform _screen;
        private readonly Text _title;
        private readonly Button[] _choices = new Button[5];
        private readonly InputField _code;
        private readonly RectTransform _scoreboard;
        private readonly Text _stats;
        private readonly Button _home;
        public bool Visible => _screen.gameObject.activeSelf;
        public string Code => _code.text;
        public string Title { set => _title.text = value; }

        public MatchMenu(RectTransform safe, string name, Action home, Action pause,
            PuzzleTheme theme = null, PuzzleAudio audio = null)
        {
            _theme = theme;
            _audio = audio;
            _home = Choice(safe, "Menú", .37f, .06f, .63f, .13f);
            _home.onClick.AddListener(home.Invoke);
            _home.gameObject.SetActive(false);
            _scoreboard = Area(safe, "Competition", .045f, .72f, .56f, .985f);
            Plate(_scoreboard, "ScoreCard", 0, .245f, 1, 1, new Color(.075f, .13f, .25f));
            _stats = Label(_scoreboard, "", .055f, .275f, .95f, .97f, 42);
            _stats.alignment = TextAnchor.MiddleLeft;
            var exit = Choice(_scoreboard, "Salir", 0, 0, .48f, .22f);
            exit.onClick.AddListener(home.Invoke);
            var stop = Choice(_scoreboard, "Pausa", .52f, 0, 1, .22f);
            stop.onClick.AddListener(pause.Invoke);
            PauseButton = stop;
            _scoreboard.gameObject.SetActive(false);
            _screen = Area(safe, "MatchMenu", 0, 0, 1, 1);
            _screen.gameObject.AddComponent<Image>().color = Ink;
            Plate(_screen, "Deck", .055f, .062f, .945f, .713f, new Color(.075f, .125f, .235f));
            Plate(_screen, "Horizon", .34f, .708f, .66f, .714f, Mint);
            if (_theme)
            {
                for (int i = 0; i < 3; i++)
                {
                    var kind = new[] { PanelKind.Coral, PanelKind.Mint, PanelKind.Azure }[i];
                    var x = .5f + (i - 1) * .125f;
                    var y = i == 1 ? .909f : .891f;
                    var tile = Area(_screen, "Emblem", x - .059f, y, x + .059f, y + .074f);
                    var face = tile.gameObject.AddComponent<Image>();
                    face.sprite = _theme.Face(kind);
                    face.color = _theme.PanelColor(kind);
                    face.preserveAspect = true;
                    face.raycastTarget = false;
                    var mark = Area(tile, "Mark", .27f, .27f, .73f, .73f).gameObject.AddComponent<Image>();
                    mark.sprite = _theme.Mark(kind);
                    mark.color = _theme.MarkColor(kind);
                    mark.preserveAspect = true;
                    mark.raycastTarget = false;
                    tile.localRotation = Quaternion.Euler(0, 0, (1 - i) * 9);
                }
            }
            var brand = Label(_screen, name.ToUpperInvariant(), .08f, .801f, .92f, .89f, 96);
            brand.fontStyle = FontStyle.BoldAndItalic;
            brand.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -4);
            _title = Label(_screen, "", .04f, .721f, .96f, .80f, 62);
            _title.fontStyle = FontStyle.Bold;
            _context = Label(_screen, "", .11f, .61f, .89f, .69f, 33);
            _context.color = new Color(.72f, .84f, 1);
            var field = Area(_screen, "RoomCode", .18f, .61f, .82f, .69f);
            var plate = field.gameObject.AddComponent<Image>();
            if (_theme) plate.sprite = _theme.InterfacePlate;
            plate.type = Image.Type.Sliced;
            plate.color = new Color(.12f, .24f, .39f);
            _code = field.gameObject.AddComponent<InputField>();
            _code.targetGraphic = plate;
            _code.textComponent = Label(field, "", .04f, 0, .96f, 1, 46);
            _code.placeholder = Label(field, "Código de sala", .04f, 0, .96f, 1, 34);
            _code.characterLimit = 16;
            _code.contentType = InputField.ContentType.Alphanumeric;
            for (var i = 0; i < _choices.Length; i++)
            {
                var bottom = .51f - i * .098f;
                _choices[i] = Choice(_screen, "", .15f, bottom, .85f, bottom + .077f);
            }
        }

        public Button PauseButton { get; }

        public void Show(string title, params (string Name, Action Select)[] choices)
        {
            _screen.SetAsLastSibling();
            _screen.gameObject.SetActive(true);
            _code.gameObject.SetActive(false);
            Title = title;
            _title.color = title switch
            {
                "Derrota" => new Color(1, .43f, .48f),
                "Victoria" => new Color(1, .79f, .28f),
                "Empate" => new Color(.67f, .67f, 1),
                _ => Mint
            };
            _context.text = title switch
            {
                "Jugar" => "Elige tu modo",
                "Versus IA" => "Elige la dificultad",
                "Victoria" or "Derrota" or "Empate" => "Fin de la partida",
                _ => ""
            };
            for (var i = 0; i < _choices.Length; i++)
            {
                var button = _choices[i];
                button.onClick.RemoveAllListeners();
                button.gameObject.SetActive(i < choices.Length);
                if (i >= choices.Length) continue;
                var caption = choices[i].Name;
                var secondary = caption is "Menú" or "Salir" or "Volver" or "Gameplay Lab";
                button.image.color = secondary ? new Color(.11f, .18f, .3f) :
                    i == 0 ? new Color(.04f, .47f, .43f) : new Color(.16f, .27f, .56f);
                var label = button.GetComponentInChildren<Text>();
                label.text = caption;
                label.color = secondary ? new Color(.73f, .85f, 1) : Color.white;
                button.GetComponent<MenuMotion>().Enter(i * .026f);
                if (_audio) button.onClick.AddListener(_audio.Interact);
                button.onClick.AddListener(choices[i].Select.Invoke);
            }
        }

        public void ShowCode() => _code.gameObject.SetActive(true);
        public void Hide() => _screen.gameObject.SetActive(false);
        public void ShowHome(bool visible) => _home.gameObject.SetActive(visible);
        public void Competition(bool active) => _scoreboard.gameObject.SetActive(active);
        public void SetStats(string text) => _stats.text = text;

        internal static RectTransform Area(RectTransform parent, string name, float left, float bottom, float right, float top)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private Text Label(RectTransform parent, string text, float left, float bottom, float right, float top, int size)
        {
            var label = Area(parent, "Label", left, bottom, right, top).gameObject.AddComponent<Text>();
            label.font = _font;
            label.text = text;
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = size;
            label.raycastTarget = false;
            return label;
        }

        private void Plate(RectTransform parent, string name, float left, float bottom, float right, float top, Color color)
        {
            var plate = Area(parent, name, left, bottom, right, top).gameObject.AddComponent<Image>();
            if (_theme) plate.sprite = _theme.InterfacePlate;
            plate.type = Image.Type.Sliced;
            plate.color = color;
            plate.raycastTarget = false;
        }

        private Button Choice(RectTransform parent, string caption, float left, float bottom, float right, float top)
        {
            var rect = Area(parent, "Action", left, bottom, right, top);
            var plate = rect.gameObject.AddComponent<Image>();
            plate.color = new Color(.105f, .19f, .29f);
            if (_theme) plate.sprite = _theme.ControlKey;
            plate.type = Image.Type.Sliced;
            rect.gameObject.AddComponent<MenuMotion>();
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            var colors = button.colors;
            colors.pressedColor = new Color(.65f, .86f, 1);
            colors.fadeDuration = .065f;
            button.colors = colors;
            Label(rect, caption, .05f, .10f, .95f, .94f, 44).fontStyle = FontStyle.Bold;
            return button;
        }
    }
}
