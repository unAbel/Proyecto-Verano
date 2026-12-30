using System.Linq;
using NUnit.Framework;
using ChainFall.Bootstrap;
using ChainFall.Features.Profile.Application;
using ChainFall.Features.Puzzle.Authoring;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;
using ChainFall.Features.Puzzle.Presentation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;
using UnityEngine.U2D;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChainFall.Tests.EditMode
{
    public sealed class PuzzleWiringTests
    {
        private const string ScenePath = "Assets/Game/Scenes/Puzzle.unity";
        private const string PuzzlePath = "Assets/Game/Features/Puzzle/";

        [Test]
        public void MobilePlayersShareSceneBackendAndBranding()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Branding/ChainFallIcon.png");
            var mark = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Game/Branding/ChainFallMark.png");
            Assert.IsNotNull(mark);
            Assert.AreEqual(1024, icon.width);
            Assert.AreEqual(icon.width, icon.height);
            Assert.Contains(icon, PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any));
            Assert.IsTrue(PlayerSettings.SplashScreen.logos.Any(item => item.logo == mark));
            foreach (var target in new[] { NamedBuildTarget.iOS, NamedBuildTarget.Android })
            {
                Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(target));
                Assert.AreEqual(ManagedStrippingLevel.Minimal, PlayerSettings.GetManagedStrippingLevel(target));
            }
            Assert.AreEqual(ScenePath, EditorBuildSettings.scenes.First(scene => scene.enabled).path);
        }

        [Test]
        public void ChainWavesAndCounterFeedbackReuseThePoolAcrossRestarts()
        {
            var loaded = SceneManager.GetSceneByPath(ScenePath).isLoaded;
            var scene = loaded ? SceneManager.GetSceneByPath(ScenePath) :
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject canvas = null;
            try
            {
                canvas = Object.Instantiate(scene.GetRootGameObjects().Single(root => root.GetComponent<Canvas>()));
                var board = canvas.GetComponentInChildren<PuzzleBoardView>(true);
                var effects = canvas.GetComponentInChildren<PuzzleEffectsView>(true);
                var theme = AssetDatabase.LoadAssetAtPath<PuzzleTheme>(PuzzlePath + "Authoring/PuzzleTheme.asset");
                board.Initialize();
                effects.Initialize();
                var count = canvas.GetComponentsInChildren<Image>(true).Length;
                for (int run = 0; run < 10; run++)
                {
                    effects.Receive(new PuzzleEvent(PuzzleEventKind.Chain, 10, new BoardPosition(2, 3), chainDepth: 5), theme);
                    effects.Receive(new PuzzleEvent(PuzzleEventKind.AttackCancelled, 10, new BoardPosition(2, 3), power: 5), theme);
                    effects.Render(15, 0, theme);
                    var particles = canvas.GetComponentsInChildren<Image>(true)
                        .Where(image => image.name.StartsWith("BoardSignal")).ToArray();
                    Assert.GreaterOrEqual(particles.Count(image => image.enabled), 4);
                    effects.Clear();
                    Assert.IsTrue(particles.All(image => !image.enabled));
                    Assert.AreEqual(count, canvas.GetComponentsInChildren<Image>(true).Length);
                }
            }
            finally
            {
                if (canvas) Object.DestroyImmediate(canvas);
                if (!loaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void AuthoredSceneBindsInputBoardEffectsAudioAndPortraitStartup()
        {
            var previous = SceneManager.GetSceneByPath(ScenePath);
            var wasLoaded = previous.isLoaded;
            var scene = wasLoaded ? previous : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var bootstrap = roots.Select(root => root.GetComponent<GameBootstrap>()).Single(value => value);
                var config = (PuzzleConfigAsset)Reference(bootstrap, "_config");
                var rules = config.CreateConfig();
                Assert.That(rules.SwapTicks, Is.EqualTo(4));
                Assert.That(rules.ClearTicks, Is.EqualTo(22));
                Assert.That(rules.FallTicks, Is.EqualTo(2));
                Assert.That(rules.Pressure, Is.Not.Null);
                Assert.That(rules.PopTick(12) - rules.PopTick(11), Is.EqualTo(4));
                Assert.That(rules.PopTick(13) - rules.PopTick(12), Is.EqualTo(2));
                var board = (PuzzleBoardView)Reference(bootstrap, "_board");
                var theme = (PuzzleTheme)Reference(bootstrap, "_theme");
                Assert.That(theme.SwapArcCells, Is.EqualTo(.043f));
                var inputSettings = new SerializedObject(Reference(bootstrap, "_input"));
                Assert.That(inputSettings.FindProperty("_verticalCancelCells").floatValue, Is.EqualTo(.65f));
                Assert.DoesNotThrow(theme.ValidateForPlay);
                var hud = (PuzzleHudView)Reference(bootstrap, "_hud");
                Assert.That(((Text)Reference(hud, "_wordmark")).text, Is.EqualTo(theme.DisplayName));
                for (var index = 0; index < PanelKinds.PlayableCount; index++)
                {
                    var kind = PanelKinds.FromPlayableIndex(index);
                    Assert.That(theme.Face(kind).name, Is.EqualTo($"{kind}Panel"));
                    Assert.That(theme.Mark(kind).name, Is.EqualTo($"{kind}Mark"));
                }
                var components = new[] { "_input", "_hud", "_effects", "_audio", "_raise", "_pauseButton",
                    "_resumeButton", "_pauseRestartButton", "_resultRestartButton", "_layout" };
                foreach (var name in components)
                    Assert.That(Reference(bootstrap, name), Is.Not.Null, name);

                Assert.That(Reference(board, "_panelPrefab"), Is.Not.Null);
                Assert.That(Reference(board, "_garbagePrefab"), Is.Not.Null);
                Assert.That(((RectTransform)Reference(board, "_motionRoot")).parent.GetComponent<RectMask2D>(), Is.Not.Null);
                Assert.That(board.GetComponent<Image>().raycastTarget, Is.True);
                Assert.That(roots.Count(root => root.GetComponent<Canvas>()), Is.EqualTo(1));
                var camera = roots.Select(root => root.GetComponent<Camera>()).Single(candidate => candidate);
                Assert.That(camera.CompareTag("MainCamera"), Is.True);
                Assert.That(camera.isActiveAndEnabled, Is.True);
                Assert.That(camera.targetDisplay, Is.Zero);
                Assert.That(camera.targetTexture, Is.Null);
                Assert.That(camera.rect, Is.EqualTo(new Rect(0, 0, 1, 1)));
                Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<AudioListener>())
                    .Count(listener => listener.isActiveAndEnabled), Is.EqualTo(1));
                var canvas = roots.Select(root => root.GetComponent<Canvas>()).Single(candidate => candidate);
                Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
                Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Not.Null);
                Assert.That(new SerializedObject(board).FindProperty("_dangerColumns").arraySize, Is.EqualTo(6));
                var input = roots.Select(root => root.GetComponent<InputSystemUIInputModule>()).Single(value => value);
                Assert.That(input.point.action.name, Is.EqualTo("Point"));
                Assert.That(input.leftClick.action.name, Is.EqualTo("Click"));
                Assert.That(input.actionsAsset.name, Is.EqualTo("InputSystem_Actions"));
                Assert.That(EditorBuildSettings.scenes.First(entry => entry.enabled).path, Is.EqualTo(ScenePath));
                Assert.That(PlayerSettings.defaultInterfaceOrientation, Is.EqualTo(UIOrientation.Portrait));

                var audio = Reference(bootstrap, "_audio");
                foreach (var cue in new[] { "swap", "pop", "combo", "chain", "incoming", "attack", "impact", "convert", "danger", "defeat" })
                {
                    var clip = (AudioClip)Reference(audio, "_" + cue);
                    Assert.That(clip.samples, Is.GreaterThan(0), cue);
                }
            }
            finally
            {
                if (!wasLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [TestCase(1080, 1920)]
        [TestCase(1080, 2340)]
        [TestCase(1080, 2400)]
        [TestCase(1536, 2048)]
        public void RoomControlsStayInsideSafeAreaAndBelowCode(int width, int height)
        {
            var safe = new GameObject("Safe", typeof(RectTransform)).GetComponent<RectTransform>();
            try
            {
                safe.sizeDelta = new Vector2(width, height);
                var theme = AssetDatabase.LoadAssetAtPath<PuzzleTheme>(PuzzlePath + "Authoring/PuzzleTheme.asset");
                var menu = new MatchMenu(safe, theme.DisplayName, () => { }, () => { }, theme);
                menu.Show("Online Versus", ("Crear", () => { }), ("Unirse", () => { }),
                    ("Buscar", () => { }), ("Volver", () => { }));
                menu.ShowCode();
                var code = safe.GetComponentInChildren<InputField>();
                var previous = ((RectTransform)code.transform).anchorMin.y;
                var buttons = safe.GetComponentsInChildren<Button>();
                Assert.AreEqual(4, buttons.Length);
                foreach (var button in buttons)
                {
                    var rect = (RectTransform)button.transform;
                    Assert.Less(rect.anchorMax.y, previous);
                    Assert.Greater(rect.anchorMin.y, 0);
                    Assert.AreSame(theme.ControlKey, button.image.sprite);
                    Assert.Greater(rect.rect.height, height * .06f);
                    previous = rect.anchorMin.y;
                }
            }
            finally { Object.DestroyImmediate(safe.gameObject); }
        }

        [Test]
        public void CompetitiveViewUsesPassiveBoardAndReusableMenu()
        {
            var wasLoaded = SceneManager.GetSceneByPath(ScenePath).isLoaded;
            var scene = wasLoaded ? SceneManager.GetSceneByPath(ScenePath) :
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject canvas = null;
            try
            {
                canvas = Object.Instantiate(scene.GetRootGameObjects().Single(root => root.GetComponent<Canvas>()));
                var layout = canvas.GetComponentInChildren<SafeAreaLayout>();
                var board = canvas.GetComponentInChildren<PuzzleBoardView>();
                var opponent = board.CreatePassiveCopy(layout.transform);
                opponent.gameObject.SetActive(true);
                Assert.IsFalse(opponent.GetComponent<PuzzleInputView>().enabled);
                Assert.IsFalse(opponent.GetComponent<CanvasGroup>().blocksRaycasts);
                Assert.IsTrue(board.GetComponent<PuzzleInputView>().enabled);
                layout.FitBackdrop();
                layout.ShowOpponent(opponent.Bounds);
                foreach (var size in new[] { new Vector2(1080, 1920), new Vector2(1536, 2048) })
                {
                    layout.Apply(size);
                    Assert.AreEqual(board.CellSize * 13, board.Bounds.rect.height, .01f);
                    Assert.AreEqual(opponent.CellSize * 13, opponent.Bounds.rect.height, .01f);
                    Assert.Greater(opponent.Bounds.anchoredPosition.y,
                        board.Bounds.anchoredPosition.y + board.Bounds.rect.height);
                }
                var count = 0;
                var menu = new MatchMenu((RectTransform)layout.transform, "ChainFall", () => { }, () => { });
                for (var i = 0; i < 5; i++)
                    menu.Show("Jugar", ("Individual", () => count++));
                var button = layout.GetComponentsInChildren<Button>().Single(item =>
                    item.GetComponentInChildren<Text>()?.text == "Individual");
                button.onClick.Invoke();
                Assert.AreEqual(1, count);
            }
            finally
            {
                if (canvas) Object.DestroyImmediate(canvas);
                if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        [TestCase(1080, 1920)]
        [TestCase(1080, 2340)]
        [TestCase(800, 1160)]
        public void SafeAreaCompositionKeepsBoardSquareAndItsControlsWithinTheAvailableArea(float width, float height)
        {
            var previous = SceneManager.GetSceneByPath(ScenePath);
            var wasLoaded = previous.isLoaded;
            var scene = wasLoaded ? previous : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var safe = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SafeAreaLayout>(true)).Single();
                var board = (RectTransform)Reference(safe, "_board");
                var controls = (RectTransform)Reference(safe, "_controls");
                var hud = (RectTransform)Reference(safe, "_hud");
                var originalBoard = board.sizeDelta;
                var originalControls = controls.sizeDelta;
                var originalHud = hud.sizeDelta;
                var originalBoardPosition = board.anchoredPosition;
                var originalControlsPosition = controls.anchoredPosition;
                var originalHudPosition = hud.anchoredPosition;
                try
                {
                    safe.Apply(new Vector2(width, height));
                    Assert.That(board.sizeDelta.x / 6f, Is.EqualTo(board.sizeDelta.y / 13f).Within(.01f));
                    Assert.That(board.sizeDelta.x, Is.InRange(300, width));
                    Assert.That(controls.anchoredPosition.y, Is.GreaterThanOrEqualTo(0));
                    Assert.That(controls.anchoredPosition.y + controls.sizeDelta.y, Is.LessThan(board.anchoredPosition.y));
                    Assert.That(board.anchoredPosition.y + board.sizeDelta.y, Is.LessThan(hud.anchoredPosition.y));
                    Assert.That(hud.anchoredPosition.y + hud.sizeDelta.y, Is.LessThanOrEqualTo(height));
                }
                finally
                {
                    board.sizeDelta = originalBoard;
                    controls.sizeDelta = originalControls;
                    hud.sizeDelta = originalHud;
                    board.anchoredPosition = originalBoardPosition;
                    controls.anchoredPosition = originalControlsPosition;
                    hud.anchoredPosition = originalHudPosition;
                }
            }
            finally
            {
                if (!wasLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void AuthoredPanelUsesSpriteLayersAndGarbageHasCrackAndRowSeams()
        {
            var panel = AssetDatabase.LoadAssetAtPath<GameObject>(PuzzlePath + "Presentation/Panel.prefab");
            var garbage = AssetDatabase.LoadAssetAtPath<GameObject>(PuzzlePath + "Presentation/GarbageBlock.prefab");
            Assert.That(panel.GetComponent<PanelView>(), Is.Not.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<SpriteAtlas>(PuzzlePath + "Presentation/Art/PuzzleArt.spriteatlas"), Is.Not.Null);
            Assert.That(panel.GetComponentsInChildren<Image>().Length, Is.EqualTo(2));
            Assert.That(panel.GetComponentsInChildren<Text>(), Is.Empty);
            Assert.That(panel.GetComponentsInChildren<Graphic>().Any(graphic => graphic.raycastTarget), Is.False);
            var view = garbage.GetComponent<GarbageView>();
            Assert.That(((Image)Reference(view, "_shell")).sprite, Is.Not.Null);
            Assert.That(((Image)Reference(view, "_fracture")).sprite, Is.Not.Null);
            Assert.That(new SerializedObject(view).FindProperty("_seams").arraySize, Is.EqualTo(PuzzleConfig.RowCount - 1));
        }

        [Test]
        public void DragCommitsBeforeReleaseAndProcessesOneBufferedStepAfterThePairUnlocks()
        {
            WithInputFixture((board, input, session) =>
            {
                var id = session.ReadPanel(0, 0).Id;
                var pointer = CreatePointer(board, .50f);
                input.OnPointerDown(pointer);
                pointer.position = ToScreen(board, .81f);
                input.OnDrag(pointer);
                Assert.That(session.ReadPanel(1, 0).Id, Is.EqualTo(id));
                Assert.That(session.ReadPanel(1, 0).Phase, Is.EqualTo(PanelPhase.Swapping));

                pointer.position = ToScreen(board, 1.88f);
                input.OnDrag(pointer);
                input.OnPointerUp(pointer);
                for (var step = 0; step < 3; step++)
                {
                    session.AdvanceOneTick();
                    input.Advance();
                }
                Assert.That(session.ReadPanel(1, 0).Id, Is.EqualTo(id));
                session.AdvanceOneTick();
                input.Advance();
                Assert.That(session.ReadPanel(2, 0).Id, Is.EqualTo(id));
                Assert.That(session.ReadPanel(2, 0).Phase, Is.EqualTo(PanelPhase.Swapping));
            });
        }

        [Test]
        public void DragHysteresisRejectsJitterAndAllowsDeliberateReversal()
        {
            WithInputFixture((board, input, session) =>
            {
                var id = session.ReadPanel(0, 0).Id;
                var pointer = CreatePointer(board, .50f);
                input.OnPointerDown(pointer);
                pointer.position = ToScreen(board, .81f);
                input.OnDrag(pointer);
                pointer.position = ToScreen(board, .54f);
                input.OnDrag(pointer);
                for (var step = 0; step < 4; step++)
                {
                    session.AdvanceOneTick();
                    input.Advance();
                }
                Assert.That(session.ReadPanel(1, 0).Id, Is.EqualTo(id));
                pointer.position = ToScreen(board, .31f);
                input.OnDrag(pointer);
                Assert.That(session.ReadPanel(1, 0).Id, Is.EqualTo(id));
                pointer.position = ToScreen(board, .25f);
                input.OnDrag(pointer);
                Assert.That(session.ReadPanel(0, 0).Id, Is.EqualTo(id));
                Assert.That(session.ReadPanel(0, 0).Phase, Is.EqualTo(PanelPhase.Swapping));
            });
        }

        [Test]
        public void PanelInterpolationKeepsTheLastVisiblePoseWhenStartingAnotherSwap()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PuzzlePath + "Presentation/Panel.prefab");
            var theme = AssetDatabase.LoadAssetAtPath<PuzzleTheme>(PuzzlePath + "Authoring/PuzzleTheme.asset");
            var instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var view = instance.GetComponent<PanelView>();
                var rect = (RectTransform)instance.transform;
                var origin = new BoardPosition(0, 0);
                var middle = new BoardPosition(1, 0);
                var target = new BoardPosition(2, 0);
                var panel = new PanelSnapshot(PanelKind.Coral, 1, PanelPhase.Stable, 0, 0, origin, 0);
                view.Render(panel, origin, 0, 0, 0, 100, theme);
                var first = new PanelSnapshot(PanelKind.Coral, 1, PanelPhase.Swapping, 0, 4, origin, 0);
                view.Render(first, middle, 0, 2, 0, 100, theme);
                Assert.That(rect.anchoredPosition.x, Is.InRange(51, 149));
                var sampled = rect.anchoredPosition;
                var second = new PanelSnapshot(PanelKind.Coral, 1, PanelPhase.Swapping, 4, 8, middle, 0);
                view.Render(second, target, 0, 4, 0, 100, theme);
                Assert.That(rect.anchoredPosition, Is.EqualTo(sampled));
                view.Render(second, target, 0, 8, 0, 100, theme);
                Assert.That(rect.anchoredPosition.x, Is.EqualTo(250).Within(.01f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PreviewKeepsItsAppearanceUntilInsertionThenBrightens(bool manual)
        {
            WithInputFixture((authoredBoard, unusedInput, session) =>
            {
                var board = UnityEngine.Object.Instantiate(authoredBoard, authoredBoard.transform.parent);
                var theme = AssetDatabase.LoadAssetAtPath<PuzzleTheme>(PuzzlePath + "Authoring/PuzzleTheme.asset");
                try
                {
                    board.Initialize();
                    Canvas.ForceUpdateCanvases();
                    if (manual)
                        Assert.That(session.TryRaise(), Is.True);

                    board.Render(session, session.Tick, theme);
                    var preview = PanelAt(board, new Vector2(.5f, .5f));
                    var previewFace = (Image)Reference(preview, "_face");
                    var previewMark = (Image)Reference(preview, "_mark");
                    var mutedFace = previewFace.color;
                    var mutedMark = previewMark.color;
                    var kind = session.ReadPreview(0);
                    Assert.That(mutedFace.a, Is.EqualTo(.65f).Within(.001f));
                    Assert.That(mutedMark.a, Is.EqualTo(.65f).Within(.001f));

                    for (var step = 0; step < 720 && session.RiseFraction < .75; step++)
                        session.AdvanceOneTick();
                    Assert.That(session.RiseFraction, Is.InRange(.75, .99));
                    Assert.That(session.InsertedRows, Is.Zero);
                    board.Render(session, session.Tick, theme);
                    Assert.That(previewFace.color, Is.EqualTo(mutedFace));
                    Assert.That(previewMark.color, Is.EqualTo(mutedMark));
                    var previewCenter = ((RectTransform)preview.transform).anchoredPosition;
                    Assert.That(previewCenter.y, Is.GreaterThan(board.CellSize));
                    Assert.That(board.TryGetBoardPosition(board.Bounds.rect.min + previewCenter, out _), Is.False);

                    for (var step = 0; step < 720 && session.InsertedRows == 0; step++)
                        session.AdvanceOneTick();
                    Assert.That(session.InsertedRows, Is.EqualTo(1));
                    var insertionTick = session.Tick;
                    Assert.That(session.ReadPanel(0, 0).InsertionTick, Is.EqualTo(insertionTick));
                    var bottom = new BoardPosition(0, 0);
                    Assert.That(session.CanSwap(bottom, new BoardPosition(1, 0)), Is.True);

                    board.Render(session, insertionTick, theme);
                    var rise = (float)session.RiseFraction;
                    var promoted = PanelAt(board, new Vector2(.5f, 1.5f + rise));
                    var face = (Image)Reference(promoted, "_face");
                    var mark = (Image)Reference(promoted, "_mark");
                    Assert.That(face.sprite, Is.EqualTo(theme.Face(kind)));
                    Assert.That(face.color, Is.EqualTo(mutedFace));
                    Assert.That(mark.color, Is.EqualTo(mutedMark));
                    Assert.That(previewFace.color.a, Is.EqualTo(.65f).Within(.001f));

                    board.Render(session, insertionTick + 2.4, theme);
                    Assert.That(face.color.a, Is.EqualTo(.825f).Within(.001f));
                    Assert.That(mark.color.a, Is.EqualTo(.825f).Within(.001f));
                    board.Render(session, insertionTick + 4.8, theme);
                    Assert.That(face.color, Is.EqualTo(theme.PanelColor(kind)));
                    Assert.That(mark.color, Is.EqualTo(theme.MarkColor(kind)));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(board.gameObject);
                }
            });
        }

        [Test]
        public void GarbageRevealUsesOnlyTheBottomLayerAndLeavesTheShellUntinted()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PuzzlePath + "Presentation/GarbageBlock.prefab");
            var theme = AssetDatabase.LoadAssetAtPath<PuzzleTheme>(PuzzlePath + "Authoring/PuzzleTheme.asset");
            var instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var view = instance.GetComponent<GarbageView>();
                const int coral = (int)PanelKind.Coral;
                const int coralLayers = coral | (coral << 3) | (coral << 6);
                var snapshot = new GarbageSnapshot(1, new BoardPosition(0, 1), new GarbageSize(3, 2),
                    GarbagePhase.Converting, 0, 24, 1, revealColors: coralLayers, revealTick: 12);
                var shell = (Image)Reference(view, "_shell");
                var fracture = (Image)Reference(view, "_fracture");
                var serialized = new SerializedObject(view);
                var reveals = serialized.FindProperty("_revealPanels");
                var joint = (Image)serialized.FindProperty("_seams").GetArrayElementAtIndex(0).objectReferenceValue;

                view.Render(snapshot, 18, 0, 100, theme);

                Assert.That(shell.color, Is.EqualTo(theme.Garbage));
                Assert.That(joint.enabled, Is.True);
                Assert.That(fracture.rectTransform.anchoredPosition.y, Is.LessThan(joint.rectTransform.anchoredPosition.y));
                for (var index = 0; index < reveals.arraySize; index++)
                {
                    var tile = (Image)reveals.GetArrayElementAtIndex(index).objectReferenceValue;
                    Assert.That(tile.enabled, Is.EqualTo(index < 3));
                    if (tile.enabled)
                    {
                        Assert.That(tile.sprite, Is.EqualTo(theme.Face(PanelKind.Coral)));
                        Assert.That(tile.rectTransform.anchoredPosition.y, Is.LessThan(joint.rectTransform.anchoredPosition.y));
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void AudioPoolCanStopAfterAVoiceHasAlreadyBeenDestroyed()
        {
            var host = new GameObject("AudioLifecycleFixture");
            try
            {
                var audio = host.AddComponent<PuzzleAudio>();
                Assert.DoesNotThrow(audio.Clear);
                audio.Initialize();
                var voices = host.GetComponents<AudioSource>();
                Assert.That(voices.Length, Is.EqualTo(6));
                audio.Initialize();
                Assert.That(host.GetComponents<AudioSource>().Length, Is.EqualTo(voices.Length));
                UnityEngine.Object.DestroyImmediate(voices[1]);
                Assert.DoesNotThrow(audio.Clear);
                Assert.DoesNotThrow(audio.Clear);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void LandingAndDangerAffectTheActualPanelPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PuzzlePath + "Presentation/Panel.prefab");
            var theme = AssetDatabase.LoadAssetAtPath<PuzzleTheme>(PuzzlePath + "Authoring/PuzzleTheme.asset");
            var instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var view = instance.GetComponent<PanelView>();
                var rect = (RectTransform)instance.transform;
                var position = new BoardPosition(1, 11);
                var panel = new PanelSnapshot(PanelKind.Coral, 1, PanelPhase.Stable, 0, 0, position, 0);
                view.Render(panel, position, 0, 5, 0, 100, theme);
                var clean = rect.anchoredPosition;
                view.NotifyLand(3);
                view.Render(panel, position, 0, 5, 0, 100, theme, .9f);
                Assert.That(rect.anchoredPosition, Is.Not.EqualTo(clean));
                Assert.That(rect.localScale.y, Is.LessThan(1));
                view.ResetForReuse();
                view.Render(panel, position, 0, 5, 0, 100, theme);
                Assert.That(rect.anchoredPosition, Is.EqualTo(clean));
                Assert.That(rect.localScale, Is.EqualTo(Vector3.one));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void CompetitionHudShowsSendingAndReceivingAtTheSameTime()
        {
            WithInputFixture((board, input, session) =>
            {
                var roots = board.gameObject.scene.GetRootGameObjects();
                var hud = roots.SelectMany(root => root.GetComponentsInChildren<PuzzleHudView>(true)).Single();
                var theme = AssetDatabase.LoadAssetAtPath<PuzzleTheme>(PuzzlePath + "Authoring/PuzzleTheme.asset");
                hud.ResetForRun();
                session.EnqueueAttack(new GarbageSize(6, 3), 0, 72);
                hud.Receive(new PuzzleEvent(PuzzleEventKind.AttackConfirmed, 0, default, panelCount: 8, size: new GarbageSize(3, 1)));
                hud.Receive(new PuzzleEvent(PuzzleEventKind.AttackConfirmed, 0, default, panelCount: 8, size: new GarbageSize(4, 1)));
                hud.Receive(new PuzzleEvent(PuzzleEventKind.RivalDelayed, 0, default, durationTicks: 70));
                hud.Render(session, 0, null, 0, theme);
                Assert.That(((Text)Reference(hud, "_incomingReadout")).text, Does.Contain("6×3"));
                Assert.That(((Text)Reference(hud, "_outgoingReadout")).text, Does.Contain("3×1 + 4×1"));
                Assert.That(((Text)Reference(hud, "_rivalStatus")).text, Does.Contain("+"));
                hud.ResetForRun();
                hud.Render(session, 0, null, 0, theme);
                Assert.That(((Text)Reference(hud, "_outgoingReadout")).text, Is.EqualTo("—"));
            });
        }

        [Test]
        public void ThemeRejectsAMissingPanelMarkBeforeRendering()
        {
            var original = AssetDatabase.LoadAssetAtPath<PuzzleTheme>(PuzzlePath + "Authoring/PuzzleTheme.asset");
            var theme = UnityEngine.Object.Instantiate(original);
            try
            {
                var serialized = new SerializedObject(theme);
                serialized.FindProperty("_panelMarks").GetArrayElementAtIndex(1).objectReferenceValue = null;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(() => theme.ValidateForPlay(), Throws.InvalidOperationException.With.Message.Contains("Amber"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(theme);
            }
        }

        [Test]
        public void SuspendingWhileGameplayIsAlreadyPausedRetriesAPendingRecord()
        {
            var config = AssetDatabase.LoadAssetAtPath<PuzzleConfigAsset>(PuzzlePath + "Authoring/EndlessPuzzleConfig.asset");
            var controller = new PuzzleSessionController(config.CreateConfig(), 1);
            controller.Pause();
            var store = new RetryOnceProfileStore();
            var profile = new ProfileService(store);
            Assert.That(profile.TryUpdateBestScore(System.Guid.NewGuid(), 150), Is.True);
            Assert.That(store.Attempts, Is.EqualTo(1));

            var host = new GameObject("Profile suspend fixture");
            try
            {
                var bootstrap = host.AddComponent<GameBootstrap>();
                SetFixtureField(bootstrap, "_profile", profile);
                SetFixtureField(bootstrap, "_controller", controller);
                SetFixtureField(bootstrap, "_isSubscribed", true);

                var suspend = typeof(GameBootstrap).GetMethod("OnApplicationPause",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.That(suspend, Is.Not.Null);
                suspend.Invoke(bootstrap, new object[] { true });
                suspend.Invoke(bootstrap, new object[] { true });

                Assert.That(controller.Board.Status, Is.EqualTo(PuzzleStatus.Paused));
                Assert.That(store.Attempts, Is.EqualTo(2));
                Assert.That(store.Saved.BestScore, Is.EqualTo(150));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private sealed class RetryOnceProfileStore : IProfileStore
        {
            public int Attempts { get; private set; }
            public ProfileState Saved { get; private set; }

            public ProfileLoad Load() => default;

            public bool TrySave(ProfileState profile, out string error)
            {
                if (++Attempts == 1)
                {
                    error = "Test disk interruption";
                    return false;
                }

                Saved = profile;
                error = null;
                return true;
            }
        }

        private static void SetFixtureField(GameBootstrap bootstrap, string name, object value) =>
            typeof(GameBootstrap).GetField(name, System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).SetValue(bootstrap, value);

        private static void WithInputFixture(System.Action<PuzzleBoardView, PuzzleInputView, PuzzleSession> exercise)
        {
            var previous = SceneManager.GetSceneByPath(ScenePath);
            var wasLoaded = previous.isLoaded;
            var scene = wasLoaded ? previous : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Canvas.ForceUpdateCanvases();
                var board = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<PuzzleBoardView>(true)).Single();
                var input = board.GetComponent<PuzzleInputView>();
                var config = AssetDatabase.LoadAssetAtPath<PuzzleConfigAsset>(PuzzlePath + "Authoring/EndlessPuzzleConfig.asset");
                var kinds = new PanelKind[PuzzleConfig.ColumnCount, PuzzleConfig.RowCount];
                kinds[0, 0] = PanelKind.Coral;
                kinds[1, 0] = PanelKind.Mint;
                kinds[2, 0] = PanelKind.Azure;
                var session = new PuzzleSession(config.CreateConfig(), 5, new BoardState(kinds));
                input.Initialize(board);
                input.Bind(new PuzzlePlayerInput(new MatchAuthority(session), ParticipantSlot.First));
                exercise(board, input, session);
            }
            finally
            {
                if (!wasLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static PanelView PanelAt(PuzzleBoardView board, Vector2 cellCenter)
        {
            var point = cellCenter * board.CellSize;
            return board.GetComponentsInChildren<PanelView>().Single(view =>
                Vector2.Distance(((RectTransform)view.transform).anchoredPosition, point) < .01f);
        }

        private static PointerEventData CreatePointer(PuzzleBoardView board, float x) =>
            new(null) { pointerId = 1, button = PointerEventData.InputButton.Left, position = ToScreen(board, x) };

        private static Vector2 ToScreen(PuzzleBoardView board, float x)
        {
            var local = board.Bounds.rect.min + new Vector2(x, 1.5f) * board.CellSize;
            return RectTransformUtility.WorldToScreenPoint(null, board.Bounds.TransformPoint(local));
        }

        private static UnityEngine.Object Reference(UnityEngine.Object target, string field)
        {
            var property = new SerializedObject(target).FindProperty(field);
            Assert.That(property, Is.Not.Null, field);
            return property.objectReferenceValue;
        }
    }
}
