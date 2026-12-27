using System.Linq;
using GenBall.Map;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GenBall.Utils.Editor.Map
{
    // Store authoring choices in the scene, including references to unnumbered objects.
    // A scene without metadata inherits its last bake, never another user's EditorPrefs.
    internal static class MapBakeSettings
    {
        internal const string Path = "Assets/Resources/Configs/SceneConfigCollection.asset";

        internal static SceneConfig[] Find(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<SceneConfig>(true)).ToArray();

        internal static SceneConfigEntry LastBake(Scene scene) =>
            AssetDatabase.LoadAssetAtPath<SceneConfigCollection>(Path)?.scenes
                .FirstOrDefault(s => s.sceneName == scene.name);

        internal static string Validate(Scene scene, out Object target)
        {
            target = null;
            if (!scene.isLoaded) return null;
            var settings = Find(scene);
            if (settings.Length > 1)
            {
                target = settings[1];
                return "当前场景有多个 SceneConfig，请合并设置并只保留一个。";
            }
            if (settings.Length == 1 && settings[0].DefaultSpawn &&
                settings[0].DefaultSpawn.gameObject.scene != scene)
            {
                target = settings[0];
                return "出生点在其他场景或预制体中，请重新选择本场景的存档点。";
            }
            return null;
        }

        internal static SavePointConfig Resolve(SceneConfig settings, SceneConfigEntry last, SavePointConfig[] points)
        {
            if (settings && settings.DefaultSpawn) return settings.DefaultSpawn;
            var previous = !settings && last != null
                ? points.FirstOrDefault(p => p.Index == last.defaultSavePointId) : null;
            return previous ? previous : points.OrderBy(p => p.Index < 0 ? int.MaxValue : p.Index)
                .ThenBy(p => ((IScenePlaceable)p).DisplayLabel).FirstOrDefault();
        }

        internal static void Read(Scene scene, SceneConfigEntry entry)
        {
            var settings = Find(scene).FirstOrDefault();
            var last = LastBake(scene);
            var name = settings ? settings.DisplayName : last?.displayName;
            entry.displayName = string.IsNullOrWhiteSpace(name) ? scene.name : name.Trim();
            var points = BakingPipeline.CollectPlaceables(scene).OfType<SavePointConfig>().ToArray();
            entry.defaultSavePointId = Resolve(settings, last, points)?.Index ?? 0;
        }
    }
}
