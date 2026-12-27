#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace GenBall.Event.Editor
{
    [CustomEditor(typeof(PlacedEventTable))]
    public class PlacedEventTableEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var table = (PlacedEventTable)target;

            EditorGUILayout.LabelField($"场景事件  ·  {table.entries.Count} 条", EditorStyles.boldLabel);

            // Validation status
            var conflictError = table.ValidateNoConflicts();
            if (conflictError != null)
            {
                EditorGUILayout.HelpBox(conflictError, MessageType.Error);
            }
            else if (table.entries.Count > 0)
            {
                EditorGUILayout.HelpBox("编号检查通过。触发区域只能执行已接入场景处理器的事件。", MessageType.Info);
            }

            EditorGUILayout.Space();

            // Reimport button
            if (GUILayout.Button("从 PlacedEvents.csv 重新导入", GUILayout.Height(26)))
            {
                PlacedEventCsvImporter.ImportFromCsv();
            }

            EditorGUILayout.Space();

            // Read-only entry list
            if (table.entries.Count > 0)
            {
                EditorGUILayout.LabelField("编辑 Assets/Editor/Configs/PlacedEvents.csv 后重新导入", EditorStyles.wordWrappedMiniLabel);
                EditorGUI.indentLevel++;
                for (int i = 0; i < table.entries.Count; i++)
                {
                    var e = table.entries[i];
                    if (e == null) continue;
                    EditorGUILayout.BeginHorizontal();
                    var label = $"[{e.id}]  {e.displayName}  {e.name}";
                    EditorGUILayout.LabelField(new GUIContent(label, e.defaultParamType), GUILayout.MinWidth(80));
                    EditorGUILayout.LabelField(e.id == GenBall.Map.SceneEventOrchestrator.SpawnEnemyId ? "可执行" : "未接入", GUILayout.Width(80));
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUI.indentLevel--;
            }
            else
            {
                EditorGUILayout.HelpBox("事件表为空，请从 CSV 导入。", MessageType.Warning);
            }
        }
    }
}
#endif
