using System;
using System.Collections.Generic;
using ChainFall.Features.Puzzle.Application;
using ChainFall.Features.Puzzle.Domain;
using ChainFall.Features.Puzzle.Presentation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChainFall.Features.Puzzle.Authoring
{
    public static class PuzzleAssetValidation
    {
        private const string DefaultPreset = "Assets/Game/Features/Puzzle/Authoring/EndlessPuzzleConfig.asset";

        internal static void Check(Object asset)
        {
            var fields = new SerializedObject(asset).GetIterator();
            while (fields.NextVisible(true))
                if (fields.propertyType == SerializedPropertyType.ObjectReference &&
                    fields.objectReferenceValue == null && !fields.objectReferenceEntityIdValue.Equals(default(EntityId)))
                    throw new InvalidOperationException("Referencia perdida en " + fields.propertyPath);
            switch (asset)
            {
                case PuzzleTheme theme:
                    theme.ValidateForPlay();
                    break;
                case PuzzleConfigAsset config:
                    config.CreateConfig();
                    foreach (AiDifficulty skill in Enum.GetValues(typeof(AiDifficulty))) config.AiSettings(skill);
                    break;
                case SurvivalPressureConfigAsset pressure:
                    pressure.CreateTuning().CreateSettings(AssetDatabase.LoadAssetAtPath<PuzzleConfigAsset>(DefaultPreset)
                        .CreateDraft(0).Puzzle.CreateDelivery());
                    break;
                case GameplayScenarioConfigAsset scenario:
                    var draft = AssetDatabase.LoadAssetAtPath<PuzzleConfigAsset>(DefaultPreset).CreateDraft(0);
                    scenario.Populate(draft);
                    if (draft.Scenario.Volleys.Length > 0 && draft.Pressure.Mode != PressureMode.Scheduled)
                        throw new ArgumentException("Selecciona Scheduled para las oleadas.");
                    draft.CreateController();
                    break;
            }
        }

        [MenuItem("ChainFall/Validate puzzle assets")]
        public static void ValidateAll()
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var errors = new List<string>();
            foreach (var type in new[] { typeof(PuzzleConfigAsset), typeof(SurvivalPressureConfigAsset),
                         typeof(GameplayScenarioConfigAsset), typeof(PuzzleTheme) })
            foreach (var guid in AssetDatabase.FindAssets("t:" + type.Name, new[] { "Assets/Game" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath(path, type);
                try
                {
                    if (!asset || !ids.Add(type.Name + "/" + asset.name))
                        throw new InvalidOperationException("Asset ausente o identidad duplicada");
                    Check(asset);
                }
                catch (Exception error) { errors.Add(path + " — " + error.Message); }
            }
            if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
            Debug.Log($"ChainFall report {ids.Count} assets válidos");
        }
    }

    [CustomEditor(typeof(PuzzleConfigAsset))]
    internal class PuzzleInspector : Editor
    {
        private BoardBrush _brush;
        private PanelKind _lockedKind = PanelKind.Coral;
        private int _width = 3;
        private int _height = 1;
        private string _paintError;
        private string _error;
        protected void OnEnable() => ValidateAsset();

        private void ValidateAsset()
        {
            try { PuzzleAssetValidation.Check(target); _error = null; }
            catch (Exception error) { _error = error.Message; }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var field = serializedObject.GetIterator();
            field.NextVisible(true);
            while (field.NextVisible(false)) Draw(field.Copy());
            if (serializedObject.ApplyModifiedProperties()) ValidateAsset();
            if (target is GameplayScenarioConfigAsset scenario && scenario.SetupForAuthoring?.UseCustomBoard == true)
                Board(scenario.SetupForAuthoring);
            if (GUILayout.Button("Validar configuración")) ValidateAsset();
            if (_error != null) EditorGUILayout.HelpBox(_error, MessageType.Error);
            if (GUILayout.Button("Guardar asset")) AssetDatabase.SaveAssetIfDirty(target);
            if (GUILayout.Button("Duplicar conservando referencias"))
            {
                var path = AssetDatabase.GetAssetPath(target);
                var copy = AssetDatabase.GenerateUniqueAssetPath(path);
                if (AssetDatabase.CopyAsset(path, copy)) Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(copy);
            }
        }

        private void Draw(SerializedProperty field)
        {
            var section = field.name switch
            {
                "InitialRows" => "Apertura y resolución · 60 ticks/s",
                "InitialRiseRowsPerSecond" => "Ascenso · filas/s",
                "GraceSeconds" => "Techo y Stop Time · segundos",
                "PanelPoints" => "Puntuación",
                "AttackWarningSeconds" => "Entrega de ataques · segundos",
                "_easy" => "Búsqueda IA · por decisión",
                "_pressureMode" => "Presión y reglas del escenario",
                _ => null
            };
            if (section != null) EditorGUILayout.LabelField(section, EditorStyles.boldLabel);
            var hint = field.name switch
            {
                "ReactionTicks" => "Intervalo entre decisiones en ticks (1–600).",
                "MaxNodes" => "Presupuesto total de nodos (1–2000).",
                "Depth" => "Movimientos previstos (1–10).",
                "Width" => "Candidatos retenidos por nivel (1–32).",
                "DecisionNoise" => "Variación de evaluación (0–10000).",
                "BoardRows" => "Primera fila abajo. Seis símbolos por fila.",
                "Garbage" => "Origen inferior izquierdo, columnas y filas desde cero.",
                "Volleys" => "Usa Scheduled. Tiempo desde el inicio en segundos.",
                "_rulesPreset" => "Vacío conserva el preset activo del Lab.",
                _ => field.tooltip
            };
            var condition = field.name switch
            {
                "ShockPanelPercent" => "_tuning.Rules.EnableShockPanels",
                "ChainedGarbageMinimumChainDepth" => "_tuning.Rules.EnableChainedGarbage",
                "BoardRows" or "Locks" or "Garbage" => "_setup.UseCustomBoard",
                _ => null
            };
            using var disabled = new EditorGUI.DisabledScope(condition != null && !serializedObject.FindProperty(condition).boolValue);
            var title = new GUIContent(field.displayName, hint);
            if (field.propertyType != SerializedPropertyType.Generic || field.isArray)
            {
                EditorGUILayout.PropertyField(field, title, true);
                return;
            }
            field.isExpanded = EditorGUILayout.Foldout(field.isExpanded, title, true);
            if (!field.isExpanded) return;
            using var indent = new EditorGUI.IndentLevelScope();
            var end = field.GetEndProperty();
            if (!field.NextVisible(true)) return;
            do
            {
                if (SerializedProperty.EqualContents(field, end)) break;
                Draw(field.Copy());
            } while (field.NextVisible(false));
        }

        private void Board(ScenarioSetup setup)
        {
            if (setup.BoardRows == null || setup.Locks == null || setup.Garbage == null ||
                Array.Exists(setup.BoardRows, line => line?.Length != PuzzleConfig.ColumnCount))
            {
                EditorGUILayout.HelpBox("Revisa las filas y colecciones del escenario.", MessageType.Warning);
                return;
            }
            EditorGUILayout.LabelField("Paneles · origen (0,0) abajo a la izquierda", EditorStyles.boldLabel);
            _brush = (BoardBrush)EditorGUILayout.EnumPopup("Pincel", _brush);
            if (_brush == BoardBrush.Locked)
                _lockedKind = (PanelKind)EditorGUILayout.EnumPopup("Panel bloqueado", _lockedKind);
            if (_brush >= BoardBrush.NormalGarbage)
            {
                _width = EditorGUILayout.IntSlider("Ancho", _width, 1, PuzzleConfig.ColumnCount);
                _height = EditorGUILayout.IntSlider("Alto", _height, 1, PuzzleConfig.RowCount);
            }
            var board = new ScenarioBoardEditor(setup);
            for (int y = PuzzleConfig.RowCount - 1; y >= 0; y--)
            {
                using var row = new EditorGUILayout.HorizontalScope();
                GUILayout.Label(y.ToString(), GUILayout.Width(22));
                for (int x = 0; x < PuzzleConfig.ColumnCount; x++)
                {
                    if (!GUILayout.Button(new GUIContent(board.ReadCell(x, y), $"({x}, {y})"))) continue;
                    Undo.RecordObject(target, "Paint scenario");
                    if (!board.TryPaint(x, y, _brush, _lockedKind, _width, _height, out _paintError)) continue;
                    EditorUtility.SetDirty(target);
                    ValidateAsset();
                }
            }
            if (!string.IsNullOrEmpty(_paintError)) EditorGUILayout.HelpBox(_paintError, MessageType.Warning);
        }
    }

    [CustomEditor(typeof(GameplayScenarioConfigAsset))]
    internal sealed class ScenarioInspector : PuzzleInspector { }
    [CustomEditor(typeof(SurvivalPressureConfigAsset))]
    internal sealed class PressureInspector : PuzzleInspector { }
    [CustomEditor(typeof(PuzzleTheme))]
    internal sealed class ThemeInspector : PuzzleInspector { }
}
