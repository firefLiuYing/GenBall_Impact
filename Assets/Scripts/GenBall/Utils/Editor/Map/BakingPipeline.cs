#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using GenBall.Event;
using GenBall.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GenBall.Utils.Editor.Map
{
    public static class BakingPipeline
    {
        private const string ConfigAssetPath = "Assets/Resources/Configs/SceneConfigCollection.asset";
        private const string TablePath = "Assets/Resources/Configs/PlacedEventTable.asset";

        [MenuItem("Tools/Bake Current Scene")]
        public static void BakeCurrentSceneStandalone()
        {
            var scene = SceneManager.GetActiveScene();
            var baked = BakeCurrentScene(CollectPlaceables(scene));
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog("烘焙当前场景", baked
                    ? $"已写入 {scene.name} 的配置。若场景有未保存的变更，请按 Ctrl+S 保存。"
                    : "未写入配置。请到 Tools → Map Scene Editor 检查并定位问题，或查看控制台。", "确定");
        }

        public static List<IScenePlaceable> CollectPlaceables(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return new List<IScenePlaceable>();
            return scene.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<MonoBehaviour>(true).OfType<IScenePlaceable>()).ToList();
        }

        public static bool RunValidation(List<IScenePlaceable> placeables, out List<string> errors,
            List<Object> targets = null)
        {
            var scene = SceneManager.GetActiveScene();
            var issues = errors = new List<string>();
            targets?.Clear();
            void Report(string message, Object target = null)
            {
                if (message == null) return;
                issues.Add(message);
                targets?.Add(target);
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
                Report("请先退出播放模式或预制体编辑模式，再烘焙当前场景。");
            if (!scene.isLoaded || string.IsNullOrEmpty(scene.path))
                Report("请先保存当前场景，烘焙将使用场景名查找配置。");
            else
                Report(MapBakeSettings.Validate(scene, out var settingsTarget), settingsTarget);

            var table = AssetDatabase.LoadAssetAtPath<PlacedEventTable>(TablePath);
            if (table) Report(table.ValidateNoConflicts(), table);
            var config = AssetDatabase.LoadAssetAtPath<SceneConfigCollection>(ConfigAssetPath);
            var entries = config?.scenes.Where(s => s.sceneName == scene.name).ToList();
            if (entries?.Count > 1)
                Report($"配置中有多个 {scene.name} 条目，请合并后重试。", config);
            if (placeables == null || placeables.Count == 0)
                Report("当前没有可烘焙的对象。请先添加存档点、敌人或触发区域。");

            var seen = new HashSet<IScenePlaceable>();
            var ids = new Dictionary<(string, int), MonoBehaviour>();
            foreach (var p in placeables ?? new List<IScenePlaceable>())
            {
                if (p is not MonoBehaviour mb || !mb || mb.gameObject.scene != scene || !seen.Add(p))
                {
                    Report("清单含失效、重复或其他场景的对象，请刷新后重试。");
                    continue;
                }

                if (p.Id >= 0 && !ids.TryAdd((p.Category, p.Id), mb))
                    Report($"{mb.name} 与 {ids[(p.Category, p.Id)].name} 的 {p.Category} 编号 {p.Id} 重复。请为副本重新分配编号。", mb);
                if (p is TriggerVolume trigger && trigger.SpawnPoint && trigger.SpawnPoint.gameObject.scene != scene)
                    Report($"{mb.name} 的刷怪点必须属于当前场景。", mb);
                if (p is SavePointConfig point && (!point.PlayerSpawnPoint || point.PlayerSpawnPoint.gameObject.scene != scene))
                    Report($"{mb.name} 的玩家出生点已丢失或属于其他场景，请重新指定。", mb);
                var error = p.Validate();
                if (!string.IsNullOrEmpty(error)) Report($"{p.DisplayLabel} · {error}", mb);
            }
            if (!seen.SetEquals(CollectPlaceables(scene)))
                Report("场景与清单不一致。请刷新后重试，避免覆盖未列出的对象。");
            return errors.Count == 0;
        }

        public static bool BakeCurrentScene(List<IScenePlaceable> placeables)
        {
            if (!RunValidation(placeables, out var errors))
            {
                Debug.LogError("[BakingPipeline] 未烘焙\n" + string.Join("\n", errors));
                return false;
            }

            var scene = SceneManager.GetActiveScene();
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("烘焙 " + scene.name);
            try
            {
                // Existing IDs are save data keys. Never renumber an existing object implicitly.
                foreach (var category in placeables.GroupBy(p => p.Category))
                {
                    var nextId = category.Max(p => p.Id) + 1;
                    foreach (var item in category.Where(p => p.Id < 0).OrderBy(p => p.DisplayLabel, System.StringComparer.Ordinal))
                    {
                        var component = (MonoBehaviour)item;
                        Undo.RegisterCompleteObjectUndo(component, "分配场景编号");
                        item.Id = nextId++;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                    }
                }

                // Build a replacement in memory. A failing conversion must not clear the live lists.
                var entry = new SceneConfigEntry { sceneName = scene.name };
                foreach (var item in placeables.OrderBy(p => p.Id))
                {
                    switch (item.BakeToConfigData())
                    {
                        case SavePointData sp: entry.savePoints.Add(sp); break;
                        case EnemySpawnData es: entry.enemySpawns.Add(es); break;
                        case SceneTriggerData st: entry.triggers.Add(st); break;
                        case MechanismData me: entry.mechanisms.Add(me); break;
                        default: throw new System.InvalidOperationException($"{item.DisplayLabel} 未提供可写入的场景数据。");
                    }
                }
                MapBakeSettings.Read(scene, entry);
                var config = GetOrCreateConfig();
                Undo.RegisterCompleteObjectUndo(config, "写入场景配置");
                var index = config.scenes.FindIndex(e => e.sceneName == scene.name);
                if (index < 0) config.scenes.Add(entry);
                else config.scenes[index] = entry;
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssetIfDirty(config);
                Undo.CollapseUndoOperations(group);
                Debug.Log($"[BakingPipeline] 已烘焙 {scene.name} · 存档点 {entry.savePoints.Count} · 敌人 {entry.enemySpawns.Count} · 触发区域 {entry.triggers.Count} · 机关 {entry.mechanisms.Count}", config);
                return true;
            }
            catch (System.Exception ex)
            {
                Undo.RevertAllDownToGroup(group);
                Debug.LogException(ex);
                return false;
            }
        }

        public static SceneConfigCollection GetOrCreateConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<SceneConfigCollection>(ConfigAssetPath);
            if (config) return config;
            if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(ConfigAssetPath)))
                throw new System.InvalidOperationException($"无法读取 {ConfigAssetPath}，请检查资源类型和脚本。");
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder("Assets/Resources/Configs"))
                AssetDatabase.CreateFolder("Assets/Resources", "Configs");
            config = ScriptableObject.CreateInstance<SceneConfigCollection>();
            AssetDatabase.CreateAsset(config, ConfigAssetPath);
            return config;
        }
    }
}
#endif
