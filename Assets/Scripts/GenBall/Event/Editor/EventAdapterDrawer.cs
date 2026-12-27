#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using GenBall.Event.Params;
using GenBall.Map;
using GenBall.Map.Editor;
using UnityEditor;
using UnityEngine;

namespace GenBall.Event.Editor
{
    [CustomPropertyDrawer(typeof(EventAdapter))]
    public class EventAdapterDrawer : PropertyDrawer
    {
        private static List<SearchableEventPopup.EventEntry> _allEvents;

        static EventAdapterDrawer()
        {
            EditorApplication.projectChanged += ClearEventCache;
            Undo.undoRedoPerformed += ClearEventCache;
        }

        internal static void ClearEventCache() => _allEvents = null;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var entriesProp = property.FindPropertyRelative("_entries");
            if (entriesProp == null) return;

            EditorGUI.BeginProperty(position, label, property);

            var y = position.y;
            var lineH = EditorGUIUtility.singleLineHeight;
            var indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            // Draw each entry as a compact row
            for (var i = 0; i < entriesProp.arraySize; i++)
            {
                var entryProp = entriesProp.GetArrayElementAtIndex(i);
                var eventIdProp = entryProp.FindPropertyRelative("eventId");
                var paramsProp = entryProp.FindPropertyRelative("parameters");

                int size = entriesProp.arraySize;
                y += DrawEntryRow(new Rect(position.x, y, position.width, lineH),
                    i, eventIdProp, paramsProp, entriesProp);
                if (entriesProp.arraySize != size) break;
            }

            // [+ Add Event] button
            var addRect = new Rect(position.x, y, 120, lineH);
            if (GUI.Button(addRect, "+ 添加事件"))
            {
                AddEmptyEntry(entriesProp);
                entriesProp.serializedObject.ApplyModifiedProperties();
            }

            y += lineH + 2;

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var entriesProp = property.FindPropertyRelative("_entries");
            if (entriesProp == null) return EditorGUIUtility.singleLineHeight;

            var lineH = EditorGUIUtility.singleLineHeight;
            var totalH = entriesProp.arraySize * (lineH + 2);

            // Check for expanded parameters
            for (var i = 0; i < entriesProp.arraySize; i++)
            {
                var paramsProp = entriesProp.GetArrayElementAtIndex(i).FindPropertyRelative("parameters");
                if (paramsProp != null && paramsProp.managedReferenceValue != null)
                    totalH += EditorGUI.GetPropertyHeight(paramsProp, true) + 2;
            }

            totalH += lineH + 2; // + Add Event button
            return totalH;
        }

        internal static void AddEmptyEntry(SerializedProperty entries)
        {
            // Unity duplicates the final element when growing an array.
            entries.arraySize++;
            var entry = entries.GetArrayElementAtIndex(entries.arraySize - 1);
            entry.FindPropertyRelative("eventId").intValue = 0;
            entry.FindPropertyRelative("parameters").managedReferenceValue = null;
        }

        internal static void SelectEvent(SerializedProperty id, SerializedProperty parameters, int newId)
        {
            if (newId == SceneEventOrchestrator.SpawnEnemyId)
            {
                if (id.intValue != newId || parameters.managedReferenceValue is not SpawnEnemyParams)
                    parameters.managedReferenceValue = new SpawnEnemyParams();
                parameters.isExpanded = true;
            }
            else if (id.intValue != newId)
                parameters.managedReferenceValue = null;
            id.intValue = newId;
        }

        private static float DrawEntryRow(Rect rowRect, int index,
            SerializedProperty eventIdProp, SerializedProperty paramsProp,
            SerializedProperty entriesProp)
        {
            var lineH = EditorGUIUtility.singleLineHeight;
            var hasParams = paramsProp.managedReferenceValue != null;

            // Layout: [label "Event"] [dropdown button] [param info or "Add Param"] [-]
            var labelW = 22f;
            var removeW = 20f;
            var paramW = eventIdProp.intValue == 0 ? 0f : Mathf.Clamp(rowRect.width * .32f, 60f, 135f);
            var dropW = Mathf.Max(1, rowRect.width - labelW - paramW - removeW - 4);

            var labelRect = new Rect(rowRect.x, rowRect.y, labelW, lineH);
            var dropRect = new Rect(rowRect.x + labelW, rowRect.y, dropW, lineH);
            var paramRect = new Rect(dropRect.xMax + 2, rowRect.y, paramW, lineH);

            EditorGUI.LabelField(labelRect, (index + 1).ToString());

            // Event ID dropdown
            BuildEventList();
            var curId = eventIdProp.intValue;
            var curEntry = _allEvents?.FirstOrDefault(e => e.id == curId);
            var currentLabel = curId != 0 && curEntry?.label != null
                ? curEntry.Value.label
                : (curId != 0 ? $"[{curId}] 未知事件" : "选择事件…");

            if (GUI.Button(dropRect, new GUIContent(currentLabel, currentLabel), EditorStyles.popup))
            {
                var events = _allEvents;
                if (entriesProp.serializedObject.targetObject is TriggerVolume)
                    events = events.Where(e => e.category != "Placed" || e.id == SceneEventOrchestrator.SpawnEnemyId).ToList();
                SearchableEventPopup.Show(GUIUtility.GUIToScreenRect(dropRect), events, curId,
                    selectedId =>
                    {
                        SelectEvent(eventIdProp, paramsProp, selectedId);
                        eventIdProp.serializedObject.ApplyModifiedProperties();
                    });
            }

            // Parameters: show type name or Add Parameter button
            if (curId == SceneEventOrchestrator.SpawnEnemyId)
            {
                if (paramsProp.managedReferenceValue is SpawnEnemyParams)
                    EditorGUI.LabelField(paramRect, "刷怪参数", EditorStyles.miniLabel);
                else if (GUI.Button(paramRect, "修复参数", EditorStyles.miniButton))
                    SelectEvent(eventIdProp, paramsProp, curId);
            }
            else if (hasParams)
            {
                var typeLabelRect = new Rect(paramRect.x, paramRect.y, paramRect.width - 22, lineH);
                var clearRect = new Rect(paramRect.xMax - 20, paramRect.y, 20, lineH);
                EditorGUI.LabelField(typeLabelRect, paramsProp.managedReferenceValue.GetType().Name,
                    EditorStyles.miniLabel);
                if (GUI.Button(clearRect, "x", EditorStyles.miniButton))
                {
                    paramsProp.managedReferenceValue = null;
                    paramsProp.serializedObject.ApplyModifiedProperties();
                    return lineH + 2;
                }
            }
            else if (eventIdProp.intValue != 0)
            {
                var suggestedTypes = EventParameterTypeDiscovery.GetSuggestedTypes(eventIdProp.intValue);
                if (suggestedTypes.Count > 0)
                {
                    if (GUI.Button(paramRect, "添加参数", EditorStyles.miniButton))
                    {
                        var menu = new GenericMenu();
                        menu.AddItem(new GUIContent("(None)"), true, () =>
                        {
                            paramsProp.managedReferenceValue = null;
                            paramsProp.serializedObject.ApplyModifiedProperties();
                        });
                        menu.AddSeparator("");
                        foreach (var t in suggestedTypes)
                        {
                            var captured = t;
                            menu.AddItem(new GUIContent(t.Name), false, () =>
                            {
                                paramsProp.managedReferenceValue = Activator.CreateInstance(captured);
                                paramsProp.serializedObject.ApplyModifiedProperties();
                            });
                        }
                        menu.ShowAsContext();
                    }
                }
            }

            // Remove button
            var removeRect = new Rect(rowRect.xMax - 20, rowRect.y, 20, lineH);
            if (GUI.Button(removeRect, "-", EditorStyles.miniButton))
            {
                entriesProp.DeleteArrayElementAtIndex(index);
                entriesProp.serializedObject.ApplyModifiedProperties();
                return lineH + 2;
            }

            var extraH = 0f;
            if (hasParams)
            {
                var detailRect = new Rect(rowRect.x, rowRect.y + lineH + 2,
                    rowRect.width, EditorGUI.GetPropertyHeight(paramsProp, true));
                EditorGUI.indentLevel++;
                EditorGUI.PropertyField(detailRect, paramsProp, new GUIContent("参数设置"), true);
                EditorGUI.indentLevel--;
                extraH = detailRect.height + 2;
            }

            return lineH + 2 + extraH;
        }

        private static void BuildEventList()
        {
            if (_allEvents != null) return;
            _allEvents = new List<SearchableEventPopup.EventEntry>();

            var enumValues = Enum.GetValues(typeof(GlobalEventId)).Cast<int>().ToHashSet();

            AddRange("System", 1, 99);
            AddRange("Player", 1000, 1999);
            AddRange("Input", 2000, 2999);
            AddRange("Weapon", 3000, 3999);
            AddRange("Enemy", 4000, 4999);
            AddRange("System", 5000, 5999);

            var table = AssetDatabase.LoadAssetAtPath<PlacedEventTable>(
                "Assets/Resources/Configs/PlacedEventTable.asset");
            if (table != null)
            {
                foreach (var entry in table.entries.Where(e => e != null).OrderBy(e => e.id))
                {
                    if (enumValues.Contains(entry.id)) continue;
                    _allEvents.Add(new SearchableEventPopup.EventEntry
                    {
                        id = entry.id,
                        label = $"[{entry.id}] {entry.displayName} ({entry.name})",
                        category = "Placed",
                    });
                }
            }
            if (!_allEvents.Any(e => e.id == SceneEventOrchestrator.SpawnEnemyId))
                _allEvents.Add(new SearchableEventPopup.EventEntry
                    { id = SceneEventOrchestrator.SpawnEnemyId, label = "[6001] 刷怪 (SpawnEnemy)", category = "Placed" });
        }

        private static void AddRange(string category, int min, int max)
        {
            foreach (var val in Enum.GetValues(typeof(GlobalEventId)).Cast<int>().OrderBy(v => v))
            {
                if (val < min || val > max) continue;
                var name = Enum.GetName(typeof(GlobalEventId), val);
                _allEvents.Add(new SearchableEventPopup.EventEntry
                {
                    id = val,
                    label = $"[{val}] {name}",
                    category = category,
                });
            }
        }
    }
}
#endif
