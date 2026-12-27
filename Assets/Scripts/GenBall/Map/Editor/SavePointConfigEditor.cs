#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace GenBall.Map
{
    [CustomEditor(typeof(SavePointConfig))]
    public class SavePointConfigEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var config = (SavePointConfig)target;
            serializedObject.Update();

            // bonfireType dropdown
            DrawBonfireTypeDropdown();

            // initiallyActive
            var initiallyActiveProp = serializedObject.FindProperty("initiallyActive");
            if (!string.IsNullOrEmpty(config.BonfireType))
                EditorGUILayout.PropertyField(initiallyActiveProp, new GUIContent("进场时生成篝火"));

            // playerSpawnPoint
            var spawnPointProp = serializedObject.FindProperty("playerSpawnPoint");
            if (spawnPointProp != null)
                EditorGUILayout.PropertyField(spawnPointProp, new GUIContent("玩家出生位置", "使用此节点的世界坐标和朝向，留空时使用当前对象。"));

            // displayName
            var displayNameProp = serializedObject.FindProperty("displayName");
            if (displayNameProp != null)
                EditorGUILayout.PropertyField(displayNameProp, new GUIContent("显示名称"));

            // index — read-only (assigned by baking pipeline)
            var indexProp = serializedObject.FindProperty("index");
            if (indexProp != null)
            {
                EditorGUILayout.LabelField("存档编号", indexProp.intValue < 0 ? "烘焙时分配" : indexProp.intValue.ToString());
            }

            serializedObject.ApplyModifiedProperties();
            var error = ((IScenePlaceable)config).Validate();
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (!string.IsNullOrEmpty(config.BonfireType) && !config.InitiallyActive)
                EditorGUILayout.HelpBox("当前场景加载时不会生成此篝火，位置仍可用作出生点。", MessageType.Info);
        }

        private void DrawBonfireTypeDropdown()
        {
            // Get the serialized property for bonfireType
            var bonfireTypeProp = serializedObject.FindProperty("bonfireType");
            if (bonfireTypeProp == null) return;

            // Build the dropdown options list
            var displayOptions = new System.Collections.Generic.List<string> { "仅作出生点" };
            var typeValues = new System.Collections.Generic.List<string> { "" };

            foreach (var t in BonfirePrefabRegistry.RegisteredTypes)
            {
                displayOptions.Add(t);
                typeValues.Add(t);
            }

            // Find current index
            var currentValue = bonfireTypeProp.stringValue;
            var currentIndex = typeValues.IndexOf(currentValue);
            if (currentIndex < 0)
            {
                currentIndex = displayOptions.Count;
                displayOptions.Add($"未注册 · {currentValue}");
                typeValues.Add(currentValue);
            }

            EditorGUI.BeginChangeCheck();
            var newIndex = EditorGUILayout.Popup("篝火类型", currentIndex, displayOptions.ToArray());
            if (EditorGUI.EndChangeCheck())
            {
                bonfireTypeProp.stringValue = typeValues[newIndex];
                serializedObject.ApplyModifiedProperties();
            }
        }
    }
}
#endif
