using System;
using System.Collections.Generic;
using System.Linq;
using GenBall.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GenBall.Utils.Editor.Map
{
    public class MapSceneEditorWindow : EditorWindow
    {
        private List<IScenePlaceable> _items = new();
        private readonly List<Object> _targets = new();
        private List<string> _errors = new();
        private Vector2 _tree, _properties, _issues;
        private IScenePlaceable _selected;
        private UnityEditor.Editor _editor;
        private string _filter = "", _status;
        private bool _refresh;
        private Scene _scene;
        private SceneConfig _settings;
        private SceneConfigEntry _last;

        [MenuItem("Tools/Map Scene Editor")]
        public static void OpenWindow()
        {
            var window = GetWindow<MapSceneEditorWindow>("地图编辑器");
            window.minSize = new Vector2(650, 420);
            window.Show();
        }

        private void OnEnable()
        {
            _refresh = true;
            Undo.undoRedoPerformed += RequestRefresh;
            EditorSceneManager.sceneDirtied += OnDirty;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= RequestRefresh;
            EditorSceneManager.sceneDirtied -= OnDirty;
            if (_editor) DestroyImmediate(_editor);
        }

        private void OnDirty(Scene scene)
        {
            if (scene == _scene) RequestRefresh();
        }

        private void OnHierarchyChange() => RequestRefresh();
        private void OnProjectChange() => RequestRefresh();
        private void RequestRefresh()
        {
            _refresh = true;
            Repaint();
        }

        private void Refresh()
        {
            _refresh = false;
            var scene = SceneManager.GetActiveScene();
            if (scene != _scene)
            {
                _filter = "";
                _status = null;
                Select(null);
            }
            _scene = scene;
            _items = BakingPipeline.CollectPlaceables(scene);
            _settings = MapBakeSettings.Find(scene).FirstOrDefault();
            _last = MapBakeSettings.LastBake(scene);
            if (!_items.Contains(_selected)) Select(null);
            if (_status != null) Check();
            else { _targets.Clear(); _errors.Clear(); }
        }

        private void Check()
        {
            _targets.Clear();
            BakingPipeline.RunValidation(_items, out _errors, _targets);
            _status = _errors.Count == 0 ? "检查通过" : $"发现 {_errors.Count} 个问题";
        }

        private void OnSelectionChange()
        {
            var go = Selection.activeGameObject;
            if (go && go.scene == _scene && go.TryGetComponent<IScenePlaceable>(out var item))
                Select(item);
        }

        private void Select(IScenePlaceable item)
        {
            if (_selected == item) return;
            _selected = item;
            if (_editor) DestroyImmediate(_editor);
            _properties = Vector2.zero;
            Repaint();
        }

        private void Locate(Object target)
        {
            if (target is MonoBehaviour component)
            {
                Select(component as IScenePlaceable);
                Selection.activeGameObject = component.gameObject;
                SceneView.lastActiveSceneView?.FrameSelected();
            }
            else if (target)
            {
                Selection.activeObject = target;
                EditorGUIUtility.PingObject(target);
            }
        }

        private void OnGUI()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.isLoaded ||
                PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                EditorGUILayout.HelpBox("退出运行或预制体编辑模式，再编辑和烘焙当前场景。", MessageType.Info);
                return;
            }
            if (UnityEngine.Event.current.type == EventType.Layout && (_refresh || scene != _scene)) Refresh();
            if (_scene != scene || _items.Any(p => !(p as MonoBehaviour))) { RequestRefresh(); return; }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label($"{scene.name}   ·   {_items.Count} 个对象", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("场景设置", EditorStyles.toolbarButton)) Select(null);
                using (new EditorGUI.DisabledScope(_last == null))
                    if (GUILayout.Button("定位配置", EditorStyles.toolbarButton))
                        Locate(AssetDatabase.LoadAssetAtPath<SceneConfigCollection>(MapBakeSettings.Path));
                if (GUILayout.Button("检查场景", EditorStyles.toolbarButton)) { Refresh(); Check(); GUIUtility.ExitGUI(); }
                if (GUILayout.Button("烘焙当前场景", EditorStyles.toolbarButton))
                {
                    Refresh();
                    Check();
                    if (_errors.Count == 0 && BakingPipeline.BakeCurrentScene(_items))
                    {
                        ShowNotification(new GUIContent("已写入配置，请保存场景以保留编号"));
                        RequestRefresh();
                    }
                    GUIUtility.ExitGUI();
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(Mathf.Clamp(position.width * .34f, 210, 375))))
                    DrawList();
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using var scroll = new EditorGUILayout.ScrollViewScope(_properties);
                    _properties = scroll.scrollPosition;
                    EditorGUI.BeginChangeCheck();
                    if (_selected is MonoBehaviour mb && mb) DrawObject(mb);
                    else DrawSettings();
                    if (EditorGUI.EndChangeCheck()) RequestRefresh();
                }
            }
            if (_status == null) return;
            GUILayout.Label(_status, EditorStyles.boldLabel);
            if (_errors.Count == 0) return;
            using var issues = new EditorGUILayout.ScrollViewScope(_issues, GUILayout.Height(Mathf.Min(130, 46 * _errors.Count)));
            _issues = issues.scrollPosition;
            for (int i = 0; i < _errors.Count; ++i)
            {
                using var row = new EditorGUILayout.HorizontalScope();
                EditorGUILayout.HelpBox(_errors[i], MessageType.Error);
                if (_targets[i] && GUILayout.Button("定位", GUILayout.Width(54))) Locate(_targets[i]);
            }
        }

        private void DrawList()
        {
            _filter = EditorGUILayout.TextField(_filter, EditorStyles.toolbarSearchField);
            using (var scroll = new EditorGUILayout.ScrollViewScope(_tree))
            {
                _tree = scroll.scrollPosition;
                var types = PlaceableTypeDiscovery.DiscoverAll();
                var groups = _items.Where(p => Matches(p, _filter)).GroupBy(p => p.Category).OrderBy(g => g.Key);
                int visible = 0;
                foreach (var group in groups)
                {
                    var name = types.FirstOrDefault(t => t.CategoryAttribute.Category == group.Key)?.CategoryAttribute.DisplayName;
                    GUILayout.Label($"{name ?? group.Key}  {group.Count()}", EditorStyles.boldLabel);
                    foreach (var item in group.OrderBy(p => p.Id))
                    {
                        visible++;
                        var component = (MonoBehaviour)item;
                        var label = item.DisplayLabel.Replace("[-1]", "[新]");
                        if (!component.gameObject.activeInHierarchy) label += "  (未激活)";
                        if (GUILayout.Toggle(_selected == item, new GUIContent(label, component.name), "Button")
                            && _selected != item)
                        {
                            Select(item);
                            Selection.activeGameObject = component.gameObject;
                        }
                    }
                }
                if (visible == 0)
                    EditorGUILayout.HelpBox(_items.Count == 0 ? "从下方添加第一个存档点，设置玩家出生位置。" : "没有匹配项，请清空搜索。", MessageType.Info);
            }
            if (GUILayout.Button("＋ 添加场景对象", GUILayout.Height(28))) ShowMenu();
        }

        internal static bool Matches(IScenePlaceable p, string filter) =>
            string.IsNullOrWhiteSpace(filter) ||
            $"{p.DisplayLabel} {p.Category} {((MonoBehaviour)p).name}".IndexOf(filter.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;

        private void DrawSettings()
        {
            GUILayout.Label("场景设置", EditorStyles.boldLabel);
            var points = _items.OfType<SavePointConfig>().OrderBy(p => p.Index).ToArray();
            var spawn = MapBakeSettings.Resolve(_settings, _last, points);
            var name = _settings ? _settings.DisplayName : _last?.displayName ?? _scene.name;
            EditorGUI.BeginChangeCheck();
            name = EditorGUILayout.DelayedTextField("显示名称", name);
            if (points.Length > 0)
            {
                var labels = points.Select(p => $"{((IScenePlaceable)p).DisplayLabel.Replace("[-1]", "[新]")}  ·  {p.name}").ToArray();
                int index = EditorGUILayout.Popup("新游戏出生点", Array.IndexOf(points, spawn), labels);
                if (index >= 0) spawn = points[index];
            }
            if (EditorGUI.EndChangeCheck())
            {
                if (!_settings)
                {
                    var go = new GameObject("Scene Settings");
                    _settings = go.AddComponent<SceneConfig>();
                    Undo.RegisterCreatedObjectUndo(go, "创建场景设置");
                }
                var serialized = new SerializedObject(_settings);
                serialized.FindProperty("displayName").stringValue = name;
                serialized.FindProperty("defaultSpawn").objectReferenceValue = spawn;
                serialized.ApplyModifiedProperties();
            }
            if (spawn && GUILayout.Button("定位出生点")) Locate(spawn);
            if (!spawn) EditorGUILayout.HelpBox("没有存档点。新游戏会回退到场景原点。", MessageType.Warning);
            EditorGUILayout.Space();
            GUILayout.Label("从场景到运行", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("1  添加对象，在场景中移动并设置属性。\n2  检查场景，点击问题旁的「定位」修正。\n3  烘焙并保存场景，再从 Launcher 开始新游戏。\n烘焙包含未激活的对象。直接修改运行时配置会被下次烘焙覆盖。", MessageType.Info);
            if (_items.Any(p => p is MechanismConfig))
                EditorGUILayout.HelpBox("机关只记录类型和位置。需要在场景中另挂行为脚本，烘焙不会自动添加交互。", MessageType.Warning);
            if (_last != null)
                GUILayout.Label($"上次烘焙    存档点 {_last.savePoints.Count}    敌人 {_last.enemySpawns.Count}    触发器 {_last.triggers.Count}    机关 {_last.mechanisms.Count}", EditorStyles.wordWrappedLabel);
            else
                GUILayout.Label("当前场景还没有烘焙记录。");
            GUILayout.Label(MapBakeSettings.Path, EditorStyles.wordWrappedMiniLabel);
        }

        private void DrawObject(MonoBehaviour mb)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("返回场景设置")) { Select(null); GUIUtility.ExitGUI(); }
                if (GUILayout.Button("在场景中定位")) Locate(mb);
            }
            GUILayout.Label(mb.name, EditorStyles.boldLabel);
            if (mb is MechanismConfig)
                EditorGUILayout.HelpBox("此组件只记录机关信息。交互行为需要单独挂载脚本。", MessageType.Info);
            if (_selected.Id >= 0 && _items.Any(p => p != _selected && p.Category == _selected.Category && p.Id == _selected.Id))
            {
                EditorGUILayout.HelpBox("编号重复。选中复制出来的对象，为副本重新分配编号。", MessageType.Warning);
                if (GUILayout.Button("将此对象标记为新增，下次烘焙分配编号"))
                {
                    Undo.RecordObject(mb, "重新分配编号");
                    _selected.Id = -1;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(mb);
                    RequestRefresh();
                }
            }
            UnityEditor.Editor.CreateCachedEditor(mb, null, ref _editor);
            if (_editor) _editor.OnInspectorGUI();
            EditorGUILayout.Space(12);
            if (GUILayout.Button("删除整个对象…") && EditorUtility.DisplayDialog("删除场景对象",
                $"将删除 {mb.name} 及其全部子对象，可用 Ctrl+Z 撤销。", "删除", "取消"))
            {
                Select(null);
                Undo.DestroyObjectImmediate(mb.gameObject);
                RequestRefresh();
                GUIUtility.ExitGUI();
            }
        }

        private void ShowMenu()
        {
            var menu = new GenericMenu();
            foreach (var info in PlaceableTypeDiscovery.DiscoverAll())
            {
                var path = info.PrefabAttribute?.PrefabPath;
                var label = info.CategoryAttribute.DisplayName;
                if (!string.IsNullOrEmpty(path) && !AssetDatabase.LoadAssetAtPath<GameObject>(path))
                    menu.AddDisabledItem(new GUIContent($"{label} (缺少预制体)", path));
                else
                    menu.AddItem(new GUIContent(label), false, () => Create(info, path));
            }
            menu.ShowAsContext();
        }

        private void Create(PlaceableTypeDiscovery.PlaceableTypeInfo info, string path)
        {
            if (_scene != SceneManager.GetActiveScene() || EditorApplication.isPlayingOrWillChangePlaymode) return;
            var prefab = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = prefab ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, _scene) : new GameObject(info.Type.Name);
            if (!prefab) go.AddComponent(info.Type);
            var item = go.GetComponent<IScenePlaceable>();
            if (item == null)
            {
                DestroyImmediate(go);
                Debug.LogError($"请检查预制体 {path} 的场景对象组件。");
                return;
            }
            if (prefab && item.IsDynamic)
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            item.Id = -1;
            var view = SceneView.lastActiveSceneView;
            if (view) go.transform.position = view.pivot;
            Undo.RegisterCreatedObjectUndo(go, "添加场景对象");
            _filter = "";
            Select(item);
            Selection.activeGameObject = go;
            RequestRefresh();
        }
    }
}
