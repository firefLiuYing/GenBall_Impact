using GenBall.Map.EnemyUnitConfig;
using UnityEditor;
using UnityEngine;

namespace GenBall.Map.Editor
{
    [CustomEditor(typeof(EnemyUnitConfigBase), true)]
    public sealed class EnemyUnitConfigEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var enemy = (EnemyUnitConfigBase)target;
            EditorGUILayout.LabelField("敌人类型", enemy.TypeName);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("patrolRadius"), new GUIContent("巡逻半径（米）"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("detectRadius"), new GUIContent("感知半径（米）"));
            var behavior = serializedObject.FindProperty("aiBehavior");
            EditorGUILayout.LabelField("AI 行为", behavior.intValue == 0 ? "近战" : $"未支持（{behavior.intValue}）");
            if (behavior.intValue != 0 && GUILayout.Button("改为近战"))
                behavior.intValue = 0;
            serializedObject.ApplyModifiedProperties();

            string error = ((IScenePlaceable)enemy).Validate();
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            EditorGUILayout.HelpBox("绿圈是出生点附近的巡逻目标范围。填 0 原地待机。橙圈是初始感知距离，之后随敌人移动。发现玩家后可追出巡逻范围。", MessageType.Info);
        }

        private void OnSceneGUI()
        {
            var enemy = (EnemyUnitConfigBase)target;
            var origin = enemy.transform.position;
            DrawRadius(origin, enemy.PatrolRadius, Color.green, "巡逻", Vector3.left);
            DrawRadius(origin, enemy.DetectRadius, new Color(1f, .65f, .16f), "感知", Vector3.right);
        }

        private static void DrawRadius(Vector3 origin, float radius, Color color, string label, Vector3 direction)
        {
            if (!float.IsFinite(radius) || radius <= 0) return;
            using (new Handles.DrawingScope(color))
            {
                Handles.DrawWireDisc(origin, Vector3.up, radius);
                Handles.Label(origin + direction * radius, $"{label} {radius:0.##} m");
            }
        }
    }
}
