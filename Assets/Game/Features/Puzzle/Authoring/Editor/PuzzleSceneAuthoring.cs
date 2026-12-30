using System;
using ChainFall.Bootstrap;
using ChainFall.Features.Puzzle.Domain;
using ChainFall.Features.Puzzle.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.U2D;

namespace ChainFall.Features.Puzzle.Authoring
{
    /// <summary>Rebuilds the shipped portrait scene from ChainFall's baked, original UI art.</summary>
    public static class PuzzleSceneAuthoring
    {
        private const string PuzzlePath = "Assets/Game/Features/Puzzle/";
        private const string ScenePath = "Assets/Game/Scenes/Puzzle.unity";
        private const string ConfigPath = PuzzlePath + "Authoring/EndlessPuzzleConfig.asset";
        private const string ThemePath = PuzzlePath + "Authoring/PuzzleTheme.asset";
        private static readonly Color Ink = Hex(0x0E1421);
        private static readonly Color Plate = Hex(0x283141);
        private static readonly Color Edge = Hex(0x576173);
        private static readonly Color Light = Hex(0xF3F6FF);
        private static readonly Color Muted = Hex(0xB6C2D4);
        private static readonly Color Mint = Hex(0x90F0C0);
        private static readonly Color Warm = Hex(0xFFAE78);

        public static void Build()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            var assets = new Art();
            var theme = BindThemeArt();
            CreateArtAtlas();
            var panel = BuildPanelPrefab();
            var garbage = BuildGarbagePrefab(assets);
            var canvas = CreateCanvas();
            LayoutImage(canvas, "PortraitInk", assets.Backdrop, Color.white, Vector2.zero, Vector2.one);

            var safe = Rect(canvas, "SafeArea");
            Fill(safe);
            var controls = Area(safe, "Controls");
            var board = Area(safe, "Board");
            var hud = Area(safe, "Hud");
            var layout = safe.gameObject.AddComponent<SafeAreaLayout>();
            Bind(layout, ("_safeArea", safe), ("_hud", hud), ("_board", board), ("_controls", controls));
            layout.Apply(new Vector2(1080, 1920));

            var boardView = BuildBoard(board, assets, panel, garbage);
            var input = board.GetComponent<PuzzleInputView>();
            var raise = BuildControls(controls, assets, out var state, out var stopFill, out var raiseButton,
                out var comboDock, out var chainDock);
            var hudView = BuildHud(hud, assets, theme.DisplayName, raiseButton, state, stopFill, out var pauseButton, out var rivalTarget);
            var effects = BuildEffects(safe, assets, boardView, rivalTarget, comboDock, chainDock);
            var pauseModal = BuildModal(safe, assets, false, out var pauseCard, out var resume, out var pauseRestart, out _);
            var defeatModal = BuildModal(safe, assets, true, out var defeatCard, out var restart, out _, out var result);
            var notice = Label(safe, "PersistenceNotice", assets.Font, 19, Muted, TextAnchor.MiddleCenter, "");
            Place(notice.rectTransform, 0, 0, 1, .045f);
            notice.gameObject.SetActive(false);
            Bind(hudView, ("_pauseModal", pauseModal), ("_defeatModal", defeatModal),
                ("_pauseCard", pauseCard), ("_defeatCard", defeatCard), ("_result", result), ("_saveMessage", notice));

            CreateInputSystem();
            var audio = CreateAudio();
            var bootstrap = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            Bind(bootstrap, ("_config", Require<PuzzleConfigAsset>(ConfigPath)), ("_theme", theme), ("_board", boardView),
                ("_input", input), ("_hud", hudView), ("_effects", effects), ("_audio", audio), ("_layout", layout),
                ("_raise", raise), ("_pauseButton", pauseButton), ("_resumeButton", resume),
                ("_pauseRestartButton", pauseRestart), ("_resultRestartButton", restart));

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save Puzzle.unity.");
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePath);
            var camera = Camera.main;
            if (!camera || !camera.isActiveAndEnabled || camera.targetDisplay != 0 || camera.targetTexture ||
                UnityEngine.Object.FindObjectsByType<AudioListener>().Length != 1 ||
                UnityEngine.Object.FindAnyObjectByType<GameBootstrap>() == null ||
                UnityEngine.Object.FindAnyObjectByType<InputSystemUIInputModule>() == null)
                throw new InvalidOperationException("The saved gameplay scene failed to reopen with its required hosts.");
            Debug.Log("ChainFall authored and reopened Puzzle.unity in EditMode.");
        }

        private static PuzzleTheme BindThemeArt()
        {
            var theme = Require<PuzzleTheme>(ThemePath);
            var faces = new UnityEngine.Object[PanelKinds.PlayableCount];
            var marks = new UnityEngine.Object[PanelKinds.PlayableCount];
            for (var index = 0; index < PanelKinds.PlayableCount; index++)
            {
                var panelName = PanelKinds.FromPlayableIndex(index).ToString();
                faces[index] = TextureAsSprite(panelName + "Panel");
                marks[index] = TextureAsSprite(panelName + "Mark");
            }
            SetArray(theme, "_panelFaces", faces);
            SetArray(theme, "_panelMarks", marks);
            Bind(theme, ("_controlKey", TextureAsSprite("ControlKey")), ("_interfacePlate", TextureAsSprite("InterfacePlate")));
            theme.ValidateForPlay();
            return theme;
        }

        private static void CreateArtAtlas()
        {
            const string path = PuzzlePath + "Presentation/Art/PuzzleArt.spriteatlas";
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
            var isNew = !atlas;
            if (isNew)
                atlas = new SpriteAtlas();
            var current = new System.Collections.Generic.HashSet<UnityEngine.Object>(atlas.GetPackables());
            var packing = atlas.GetPackingSettings();
            packing.enableRotation = false;
            packing.enableTightPacking = false;
            packing.padding = 4;
            atlas.SetPackingSettings(packing);
            atlas.SetIncludeInBuild(true);
            var sprites = new System.Collections.Generic.List<UnityEngine.Object>();
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { PuzzlePath + "Presentation/Art" }))
            {
                var assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (assetPath.EndsWith("/PortraitInk.png", StringComparison.Ordinal))
                    continue;
                var sprite = Require<Sprite>(assetPath);
                if (!current.Contains(sprite))
                    sprites.Add(sprite);
            }
            atlas.Add(sprites.ToArray());
            if (isNew)
                AssetDatabase.CreateAsset(atlas, path);
            else
                EditorUtility.SetDirty(atlas);
        }

        private static PanelView BuildPanelPrefab()
        {
            var root = Rect(null, "Panel");
            CenterAtOrigin(root);
            var face = MakeImage(root, "RaisedFace", null, Color.white);
            Fill(face.rectTransform);
            var mark = MakeImage(root, "InlaidMark", null, Color.white);
            var view = root.gameObject.AddComponent<PanelView>();
            Bind(view, ("_rect", root), ("_face", face), ("_mark", mark));
            return SavePrefab(view, PuzzlePath + "Presentation/Panel.prefab");
        }

        private static GarbageView BuildGarbagePrefab(Art art)
        {
            var root = Rect(null, "GarbageBlock");
            CenterAtOrigin(root);
            var shell = MakeImage(root, "FacetedShell", art.Garbage, Hex(0x77709F), Image.Type.Sliced);
            Fill(shell.rectTransform);
            var seams = new UnityEngine.Object[PuzzleConfig.RowCount - 1];
            for (var index = 0; index < seams.Length; index++)
            {
                var line = MakeImage(root, "LayerJoint", art.Rail, Hex(0xC0A8DD));
                line.color = new Color(.77f, .67f, .95f, .51f);
                line.rectTransform.anchorMin = new Vector2(.09f, 0);
                line.rectTransform.anchorMax = new Vector2(.91f, 0);
                line.rectTransform.sizeDelta = new Vector2(0, 4);
                line.enabled = false;
                seams[index] = line;
            }
            var previewPanels = new UnityEngine.Object[PuzzleConfig.ColumnCount];
            for (var column = 0; column < previewPanels.Length; column++)
            {
                var preview = MakeImage(root, "ReleasedTile", null, Color.white);
                preview.rectTransform.anchorMin = preview.rectTransform.anchorMax = new Vector2(.5f, 0);
                preview.enabled = false;
                previewPanels[column] = preview;
            }
            var crack = MakeImage(root, "ConversionFracture", art.Fracture, Color.white);
            crack.rectTransform.anchorMin = crack.rectTransform.anchorMax = new Vector2(.5f, 0);
            crack.enabled = false;
            var view = root.gameObject.AddComponent<GarbageView>();
            Bind(view, ("_rect", root), ("_shell", shell), ("_fracture", crack));
            SetArray(view, "_seams", seams);
            SetArray(view, "_revealPanels", previewPanels);
            return SavePrefab(view, PuzzlePath + "Presentation/GarbageBlock.prefab");
        }

        private static PuzzleBoardView BuildBoard(RectTransform board, Art art, PanelView panel, GarbageView garbage)
        {
            var shell = LayoutImage(board, "BoardFrame", art.Frame, Hex(0x606774), Vector2.zero, Vector2.one, Image.Type.Sliced);
            shell.rectTransform.offsetMin = new Vector2(-22, -18);
            shell.rectTransform.offsetMax = new Vector2(22, 20);
            var interior = LayoutImage(board, "BoardRecess", art.RailPlate, Hex(0x121927), Vector2.zero, Vector2.one, Image.Type.Sliced);
            interior.raycastTarget = false;
            var hit = board.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            var viewport = Rect(board, "BoardViewport");
            Fill(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var preview = MakeImage(viewport, "PreviewBed", art.RailPlate, Hex(0x192836), Image.Type.Sliced);
            preview.rectTransform.anchorMin = new Vector2(0, 0);
            preview.rectTransform.anchorMax = new Vector2(1, 0);
            preview.rectTransform.pivot = new Vector2(.5f, 0);
            for (var row = 0; row < PuzzleConfig.RowCount; row++)
            for (var column = 0; column < PuzzleConfig.ColumnCount; column++)
            {
                var min = new Vector2((column + .037f) / PuzzleConfig.ColumnCount, (row + 1.043f) / 13f);
                var max = new Vector2((column + .963f) / PuzzleConfig.ColumnCount, (row + 1.957f) / 13f);
                LayoutImage(viewport, "CellRecess", art.Cell, Hex(0x283248), min, max);
            }
            var motion = Rect(viewport, "BoardMotion");
            Fill(motion);
            var panelLayer = Rect(motion, "Panels");
            Fill(panelLayer);
            var garbageLayer = Rect(motion, "Garbage");
            Fill(garbageLayer);
            var divider = MakeImage(viewport, "PreviewDivider", art.Stroke, new Color(.66f, .84f, .92f, .90f));
            divider.rectTransform.anchorMin = new Vector2(.024f, 0);
            divider.rectTransform.anchorMax = new Vector2(.976f, 0);
            divider.rectTransform.sizeDelta = new Vector2(0, 4);
            var selection = MakeImage(motion, "DragSelection", art.Selection, Mint);
            var neighbor = MakeImage(motion, "DragTarget", art.Selection, Mint);
            CenterAtOrigin(selection.rectTransform);
            CenterAtOrigin(neighbor.rectTransform);
            selection.enabled = neighbor.enabled = false;
            var danger = LayoutImage(board, "DangerCeiling", art.Rail, Warm, new Vector2(0, 1), Vector2.one);
            danger.rectTransform.sizeDelta = new Vector2(0, 9);
            danger.enabled = false;
            var dangerCountdown = MakeFill(board, "DangerCountdown", art.Plate, Warm, .01f, .983f, .99f, .989f);
            dangerCountdown.enabled = false;
            var dangerColumns = new UnityEngine.Object[PuzzleConfig.ColumnCount];
            for (var column = 0; column < dangerColumns.Length; column++)
            {
                var start = column / (float)PuzzleConfig.ColumnCount;
                var end = (column + 1f) / PuzzleConfig.ColumnCount;
                var edge = LayoutImage(board, "ThreatColumn", art.Stroke, Warm, new Vector2(start, .972f), new Vector2(end, .994f));
                edge.enabled = false;
                dangerColumns[column] = edge;
            }
            var view = board.gameObject.AddComponent<PuzzleBoardView>();
            board.gameObject.AddComponent<PuzzleInputView>();
            Bind(view, ("_boardRect", board), ("_motionRoot", motion), ("_panelLayer", panelLayer), ("_garbageLayer", garbageLayer),
                ("_previewDivider", divider.rectTransform), ("_previewBed", preview.rectTransform), ("_activeSelection", selection),
                ("_neighborSelection", neighbor), ("_dangerRail", danger), ("_dangerCountdown", dangerCountdown),
                ("_panelPrefab", panel), ("_garbagePrefab", garbage));
            SetArray(view, "_dangerColumns", dangerColumns);
            return view;
        }

        private static RaiseInputView BuildControls(RectTransform controls, Art art, out Text state,
            out Image stopFill, out Button raiseButton, out RectTransform comboDock, out RectTransform chainDock)
        {
            var readouts = LayoutImage(controls, "ChainAndComboRail", art.RailPlate, Hex(0x202B3A),
                new Vector2(0, .75f), Vector2.one, Image.Type.Sliced).rectTransform;
            comboDock = Rect(readouts, "ComboDock");
            Place(comboDock, .06f, .08f, .48f, .92f);
            chainDock = Rect(readouts, "ChainDock");
            Place(chainDock, .53f, .08f, .94f, .92f);

            var statePlate = LayoutImage(controls, "StackStatus", art.RailPlate, Hex(0x304054), Vector2.zero,
                new Vector2(.49f, .70f), Image.Type.Sliced).rectTransform;
            state = LayoutLabel(statePlate, "StackValue", art.Font, 27, Light, TextAnchor.MiddleLeft,
                "PRÓXIMA FILA", .07f, .47f, .96f, .88f, true);
            LayoutLabel(statePlate, "StopCaption", art.Font, 16, Muted, TextAnchor.MiddleLeft,
                "STOP", .07f, .10f, .28f, .43f, true);
            LayoutImage(statePlate, "StopTrack", art.Plate, Ink, new Vector2(.27f, .23f), new Vector2(.92f, .34f));
            stopFill = MakeFill(statePlate, "StopTime", art.Plate, Mint, .27f, .23f, .92f, .34f);

            raiseButton = MakeButton(controls, "RaiseButton", art.Key, Mint, new Vector2(.515f, 0), new Vector2(1, .70f));
            var raiseRect = (RectTransform)raiseButton.transform;
            LayoutImage(raiseRect, "RaiseIcon", art.Raise, Ink, new Vector2(.08f, .23f), new Vector2(.25f, .80f));
            LayoutLabel(raiseRect, "RaiseLabel", art.Font, 33, Ink, TextAnchor.MiddleLeft,
                "SUBIR FILA", .25f, .10f, .96f, .91f, true);
            return raiseButton.gameObject.AddComponent<RaiseInputView>();
        }

        private static PuzzleHudView BuildHud(RectTransform hud, Art art, string displayName, Button raise, Text status, Image stopFill,
            out Button pause, out RectTransform rivalTarget)
        {
            var scoreFrame = LayoutImage(hud, "ScoreFrame", art.Frame, Hex(0x303D50), new Vector2(0, .53f),
                Vector2.one, Image.Type.Sliced).rectTransform;
            var wordmark = LayoutLabel(scoreFrame, "Wordmark", art.Font, 34, Light, TextAnchor.MiddleLeft,
                displayName, .039f, .44f, .40f, .96f, true);
            var pace = LayoutLabel(scoreFrame, "Pace", art.Font, 17, Muted, TextAnchor.MiddleLeft,
                "0.24 FILAS/S", .042f, .10f, .35f, .48f, true);
            LayoutLabel(scoreFrame, "ScoreCaption", art.Font, 17, Muted, TextAnchor.MiddleLeft,
                "PUNTOS", .43f, .63f, .65f, .95f, true);
            var score = LayoutLabel(scoreFrame, "Score", art.Font, 48, Light, TextAnchor.MiddleLeft,
                "0", .424f, .08f, .66f, .67f, true);
            LayoutLabel(scoreFrame, "RecordCaption", art.Font, 17, Muted, TextAnchor.MiddleLeft,
                "RÉCORD", .68f, .63f, .87f, .95f, true);
            var best = LayoutLabel(scoreFrame, "Record", art.Font, 39, Light, TextAnchor.MiddleLeft,
                "0", .674f, .11f, .866f, .65f, true);
            pause = MakeButton(scoreFrame, "PauseButton", art.Key, Hex(0x566D88), new Vector2(.88f, .13f),
                new Vector2(.98f, .88f));
            LayoutImage((RectTransform)pause.transform, "PauseIcon", art.Pause, Light, new Vector2(.15f, .18f), new Vector2(.85f, .83f));

            var rail = LayoutImage(hud, "CompetitionRail", art.RailPlate, Hex(0x29364A), Vector2.zero,
                new Vector2(1, .49f), Image.Type.Sliced).rectTransform;
            var rival = LayoutLabel(rail, "RivalChargeLabel", art.Font, 19, Light, TextAnchor.MiddleLeft,
                "PRESIÓN SIMULADA", .036f, .60f, .47f, .92f, true);
            LayoutImage(rail, "RivalChargeTrack", art.Plate, Ink, new Vector2(.48f,.72f), new Vector2(.959f,.82f));
            var charge = MakeFill(rail, "RivalCharge", art.Plate, Warm, .48f, .72f, .959f, .82f);
            LayoutImage(rail, "LaneDivider", null, Edge, new Vector2(.50f, .095f), new Vector2(.502f, .55f));
            LayoutLabel(rail, "IncomingCaption", art.Font, 17, Warm, TextAnchor.MiddleLeft,
                "ENTRANTE", .036f, .37f, .24f, .61f, true);
            var incoming = LayoutLabel(rail, "IncomingReadout", art.Font, 22, Light, TextAnchor.MiddleLeft,
                "EN ESPERA", .036f, .057f, .331f, .43f, true);
            var outgoingCaption = LayoutLabel(rail, "OutgoingCaption", art.Font, 17, Mint, TextAnchor.MiddleLeft,
                "SALIENTE", .527f, .36f, .77f, .61f, true);
            var outgoing = LayoutLabel(rail, "OutgoingReadout", art.Font, 22, Light, TextAnchor.MiddleLeft,
                "—", .527f, .057f, .836f, .43f, true);
            var incomingShapes = BuildShapeSlots(rail, art.Garbage, "IncomingShape", .345f, .052f, 3, Warm);
            var outgoingShapes = BuildShapeSlots(rail, art.Garbage, "OutgoingShape", .855f, .048f, 3, Mint);
            rivalTarget = Rect(rail, "AttackArrival");
            Place(rivalTarget, .91f, .54f, .97f, .69f);

            var view = hud.gameObject.AddComponent<PuzzleHudView>();
            Bind(view, ("_wordmark", wordmark), ("_score", score), ("_best", best), ("_pace", pace), ("_rivalStatus", rival),
                ("_incomingReadout", incoming), ("_outgoingReadout", outgoing), ("_outgoingCaption", outgoingCaption),
                ("_status", status), ("_stopFill", stopFill), ("_raise", raise),
                ("_raisePlate", raise.targetGraphic), ("_rivalCharge", charge));
            SetArray(view, "_incomingShapes", incomingShapes);
            SetArray(view, "_outgoingShapes", outgoingShapes);
            return view;
        }

        private static UnityEngine.Object[] BuildShapeSlots(RectTransform parent, Sprite sprite, string name,
            float start, float spacing, int count, Color color)
        {
            var items = new UnityEngine.Object[count];
            for (var index = 0; index < count; index++)
            {
                var icon = MakeImage(parent, name, sprite, color, Image.Type.Sliced);
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(start + index * spacing, .28f);
                icon.enabled = false;
                items[index] = icon;
            }
            return items;
        }

        private static Image MakeFill(RectTransform parent, string name, Sprite sprite, Color color,
            float minX, float minY, float maxX, float maxY)
        {
            var fill = LayoutImage(parent, name, sprite, color, new Vector2(minX, minY), new Vector2(maxX, maxY),
                Image.Type.Filled);
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0;
            return fill;
        }

        private static PuzzleEffectsView BuildEffects(RectTransform safe, Art art, PuzzleBoardView view, RectTransform target,
            RectTransform comboDock, RectTransform chainDock)
        {
            var effects = Rect(safe, "PuzzleEffects");
            Fill(effects);
            var presenter = effects.gameObject.AddComponent<PuzzleEffectsView>();
            Bind(presenter, ("_board", view), ("_layer", effects), ("_rivalTarget", target),
                ("_comboDock", comboDock), ("_chainDock", chainDock), ("_shard", art.Shard),
                ("_ring", art.Ring), ("_stroke", art.Stroke), ("_attackShell", art.Garbage), ("_font", art.Font));
            return presenter;
        }

        private static CanvasGroup BuildModal(RectTransform safe, Art art, bool finished, out RectTransform card,
            out Button primary, out Button secondary, out Text result)
        {
            var overlay = LayoutImage(safe, finished ? "DefeatDialog" : "PauseDialog", null,
                new Color(.022f, .031f, .060f, .81f), Vector2.zero, Vector2.one);
            overlay.raycastTarget = true;
            var group = overlay.gameObject.AddComponent<CanvasGroup>();
            card = LayoutImage(overlay.rectTransform, finished ? "ResultCard" : "PauseCard", art.Frame, Plate,
                new Vector2(.095f, .29f), new Vector2(.905f, .70f), Image.Type.Sliced).rectTransform;
            var bar = LayoutImage(card, "DialogAccent", art.Rail, finished ? Warm : Mint,
                new Vector2(.28f, .87f), new Vector2(.72f, .89f));
            bar.raycastTarget = false;
            LayoutLabel(card, "DialogTitle", art.Font, 49, Light, TextAnchor.MiddleCenter,
                finished ? "PILA COMPLETA" : "EN PAUSA", .06f, .66f, .94f, .85f, true);
            result = null;
            if (finished)
            {
                result = LayoutLabel(card, "RunResult", art.Font, 64, Mint, TextAnchor.MiddleCenter,
                    "0", .09f, .30f, .91f, .67f, true);
            }
            primary = MakeButton(card, finished ? "RetryButton" : "ResumeButton", art.Plate, Mint,
                new Vector2(.12f, finished ? .10f : .38f), new Vector2(.88f, finished ? .265f : .60f));
            LayoutLabel((RectTransform)primary.transform, "PrimaryText", art.Font, 32, Ink, TextAnchor.MiddleCenter,
                finished ? "REINTENTAR" : "CONTINUAR", .05f, .10f, .95f, .90f, true);
            secondary = null;
            if (!finished)
            {
                secondary = MakeButton(card, "RestartButton", art.Plate, Edge, new Vector2(.12f, .12f), new Vector2(.88f, .32f));
                LayoutLabel((RectTransform)secondary.transform, "RestartText", art.Font, 29, Light, TextAnchor.MiddleCenter,
                    "REINICIAR", .05f, .10f, .95f, .90f, true);
            }
            overlay.gameObject.SetActive(false);
            return group;
        }

        private static void CreateCamera()
        {
            var root = new GameObject("GameplayCamera", typeof(Camera), typeof(AudioListener));
            root.tag = "MainCamera";
            root.transform.position = new Vector3(0, 0, -10);
            var camera = root.GetComponent<Camera>();
            camera.orthographic = true;
            camera.cullingMask = 0;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Ink;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.targetDisplay = 0;
        }

        private static RectTransform CreateCanvas()
        {
            var root = Rect(null, "PuzzleCanvas");
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = .38f;
            root.gameObject.AddComponent<GraphicRaycaster>();
            return root;
        }

        private static void CreateInputSystem()
        {
            var root = new GameObject("EventSystem", typeof(EventSystem));
            var input = root.AddComponent<InputSystemUIInputModule>();
            input.AssignDefaultActions();
            var map = Require<InputActionAsset>("Assets/Settings/InputSystem_Actions.inputactions");
            input.actionsAsset = map;
            input.point = InputActionReference.Create(map.FindAction("UI/Point", true));
            input.leftClick = InputActionReference.Create(map.FindAction("UI/Click", true));
            input.move = InputActionReference.Create(map.FindAction("UI/Navigate", true));
            input.submit = InputActionReference.Create(map.FindAction("UI/Submit", true));
            input.cancel = InputActionReference.Create(map.FindAction("UI/Cancel", true));
            input.scrollWheel = InputActionReference.Create(map.FindAction("UI/ScrollWheel", true));
            input.rightClick = InputActionReference.Create(map.FindAction("UI/RightClick", true));
            input.middleClick = InputActionReference.Create(map.FindAction("UI/MiddleClick", true));
            input.trackedDevicePosition = InputActionReference.Create(map.FindAction("UI/TrackedDevicePosition", true));
            input.trackedDeviceOrientation = InputActionReference.Create(map.FindAction("UI/TrackedDeviceOrientation", true));
        }

        private static PuzzleAudio CreateAudio()
        {
            var root = new GameObject("PuzzleAudio");
            var audio = root.AddComponent<PuzzleAudio>();
            foreach (var name in new[] { "Swap", "Pop", "Combo", "Chain", "Incoming", "Attack", "Impact", "Convert", "Danger", "Defeat" })
                Bind(audio, ("_" + char.ToLowerInvariant(name[0]) + name.Substring(1), Require<AudioClip>(PuzzlePath + "Presentation/Audio/" + name + ".wav")));
            return audio;
        }

        private static T SavePrefab<T>(T instance, string path) where T : Component
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(instance.gameObject, path);
            UnityEngine.Object.DestroyImmediate(instance.gameObject);
            if (!prefab || !prefab.TryGetComponent<T>(out var view))
                throw new InvalidOperationException($"Could not save required prefab {path}.");
            return view;
        }

        private static RectTransform Rect(RectTransform parent, string name)
        {
            var item = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)item.transform;
            if (parent)
                rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Area(RectTransform parent, string name)
        {
            var area = Rect(parent, name);
            area.anchorMin = area.anchorMax = new Vector2(.5f, 0);
            area.pivot = new Vector2(.5f, 0);
            return area;
        }

        private static void CenterAtOrigin(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.one * .5f;
        }

        private static void Fill(RectTransform rect) => Place(rect, 0, 0, 1, 1);

        private static void Place(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
        {
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Image MakeImage(RectTransform parent, string name, Sprite sprite, Color color, Image.Type type = Image.Type.Simple)
        {
            var image = Rect(parent, name).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = type;
            if (type == Image.Type.Sliced)
                image.pixelsPerUnitMultiplier = .56f;
            image.raycastTarget = false;
            return image;
        }

        private static Image LayoutImage(RectTransform parent, string name, Sprite sprite, Color color,
            Vector2 min, Vector2 max, Image.Type type = Image.Type.Simple)
        {
            var image = MakeImage(parent, name, sprite, color, type);
            Place(image.rectTransform, min.x, min.y, max.x, max.y);
            return image;
        }

        private static Text Label(RectTransform parent, string name, Font font, int size, Color color, TextAnchor anchor,
            string value, bool bold = false)
        {
            var label = Rect(parent, name).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.color = color;
            label.alignment = anchor;
            label.text = value;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Min(size, 12);
            label.resizeTextMaxSize = size;
            label.raycastTarget = false;
            return label;
        }

        private static Text LayoutLabel(RectTransform parent, string name, Font font, int size, Color color,
            TextAnchor anchor, string value, float xMin, float yMin, float xMax, float yMax, bool bold = false)
        {
            var label = Label(parent, name, font, size, color, anchor, value, bold);
            Place(label.rectTransform, xMin, yMin, xMax, yMax);
            return label;
        }

        private static Button MakeButton(RectTransform parent, string name, Sprite sprite, Color color, Vector2 min, Vector2 max)
        {
            var hit = LayoutImage(parent, name, sprite, color, min, max, Image.Type.Sliced);
            hit.raycastTarget = true;
            var button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            var palette = ColorBlock.defaultColorBlock;
            palette.normalColor = Color.white;
            palette.highlightedColor = Hex(0xF2F7FF);
            palette.pressedColor = Hex(0xBFCFDF);
            palette.disabledColor = Hex(0x868D9C);
            palette.fadeDuration = .08f;
            button.colors = palette;
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            return button;
        }

        private static Color Hex(int color) =>
            new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255);

        private static T Require<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) is T asset
                ? asset : throw new InvalidOperationException($"Missing {typeof(T).Name} at {path}.");

        private static void Bind(UnityEngine.Object component, params (string Name, UnityEngine.Object Value)[] fields)
        {
            var serialized = new SerializedObject(component);
            foreach (var field in fields)
            {
                var property = serialized.FindProperty(field.Name)
                    ?? throw new InvalidOperationException($"{component.name} has no field {field.Name}.");
                property.objectReferenceValue = field.Value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(UnityEngine.Object component, string field, UnityEngine.Object[] values)
        {
            var serialized = new SerializedObject(component);
            var property = serialized.FindProperty(field)
                ?? throw new InvalidOperationException($"{component.name} has no array {field}.");
            property.arraySize = values.Length;
            for (var index = 0; index < values.Length; index++)
                property.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Sprite TextureAsSprite(string name, int border = 0)
        {
            var path = PuzzlePath + "Presentation/Art/" + name + ".png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                throw new InvalidOperationException($"Texture was not imported: {path}.");
            var slice = new Vector4(border, border, border, border);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                importer.mipmapEnabled || importer.spriteBorder != slice ||
                importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100;
                importer.spriteBorder = slice;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
            return Require<Sprite>(path);
        }

        private sealed class Art
        {
            public Art()
            {
                Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (!Font)
                    throw new InvalidOperationException("PuzzleSceneAuthoring requires LegacyRuntime.ttf.");
            }

            public Font Font { get; }
            public Sprite Backdrop { get; } = TextureAsSprite("PortraitInk");
            public Sprite Plate { get; } = TextureAsSprite("InterfacePlate", 23);
            public Sprite Frame { get; } = TextureAsSprite("BoardFrame", 37);
            public Sprite Key { get; } = TextureAsSprite("ControlKey", 28);
            public Sprite RailPlate { get; } = TextureAsSprite("RailPlate", 23);
            public Sprite Stroke { get; } = TextureAsSprite("SignalStroke");
            public Sprite Garbage { get; } = TextureAsSprite("GarbageShell", 29);
            public Sprite Cell { get; } = TextureAsSprite("CellRecess");
            public Sprite Fracture { get; } = TextureAsSprite("GarbageFracture");
            public Sprite Ring { get; } = TextureAsSprite("ImpactRing");
            public Sprite Shard { get; } = TextureAsSprite("Shard");
            public Sprite Raise { get; } = TextureAsSprite("RaiseMark");
            public Sprite Pause { get; } = TextureAsSprite("PauseMark");
            public Sprite Selection { get; } = TextureAsSprite("SelectionCorners");
            public Sprite Rail { get; } = TextureAsSprite("DangerSegments");
        }
    }
}
