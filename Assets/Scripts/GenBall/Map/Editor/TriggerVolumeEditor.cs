#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace GenBall.Map.Editor
{
    [CustomEditor(typeof(TriggerVolume))]
    public class TriggerVolumeEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            // Trigger name
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("triggerName"),
                new GUIContent("区域名称"));
            EditorGUILayout.Space();

            // ── Events ──
            EditorGUILayout.LabelField("进入区域时按顺序执行", EditorStyles.boldLabel);
            var onEnterProp = serializedObject.FindProperty("onEnter");
            EditorGUILayout.PropertyField(onEnterProp, new GUIContent("Events"), true);
            EditorGUILayout.Space();

            // ── Collision settings ──
            EditorGUILayout.LabelField("谁可以触发", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("targetLayers"), new GUIContent("目标层"));
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("radius"),
                new GUIContent("半径（米）"));
            var mode = serializedObject.FindProperty("triggerBehavior");
            mode.enumValueIndex = EditorGUILayout.Popup("触发方式", mode.enumValueIndex,
                new[] { "仅一次", "可重复", "限制次数" });
            var behavior = (TriggerBehavior)mode.intValue;
            if (behavior == TriggerBehavior.Limited)
                EditorGUILayout.PropertyField(
                    serializedObject.FindProperty("maxFireCount"),
                    new GUIContent("最多触发次数"));
            if (behavior != TriggerBehavior.Once)
                EditorGUILayout.PropertyField(serializedObject.FindProperty("cooldownSeconds"),
                    new GUIContent("冷却（秒）"));

            serializedObject.ApplyModifiedProperties();
            var trigger = (TriggerVolume)target;
            if (trigger.TargetLayers.value == -1)
                EditorGUILayout.HelpBox("当前所有层都可触发，包括敌人。仅由玩家触发时请只勾选 Player。", MessageType.Warning);
            bool hasSpawn = false, hasGlobal = false;
            foreach (var entry in trigger.OnEnter.Entries)
            {
                if (entry == null) continue;
                hasSpawn |= entry.eventId == SceneEventOrchestrator.SpawnEnemyId;
                hasGlobal |= System.Enum.IsDefined(typeof(GenBall.Event.GlobalEventId), entry.eventId);
            }
            if (hasSpawn || trigger.SpawnPoint)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("spawnPoint"),
                    new GUIContent("统一刷怪点（可选）"));
                serializedObject.ApplyModifiedProperties();
                EditorGUILayout.HelpBox(trigger.SpawnPoint
                    ? "烘焙时所有刷怪事件都采用该点的位置与旋转。清空后恢复各自的手动值。"
                    : "留空使用每条事件中的世界坐标。也可以拖入场景中的 Transform 指定刷怪点。", MessageType.Info);
            }
            if (hasGlobal)
                EditorGUILayout.HelpBox("全局事件直接发送到事件总线。请确认订阅者与参数类型匹配。", MessageType.Warning);
            var error = trigger.Validate();
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
        }
    }
}
#endif
