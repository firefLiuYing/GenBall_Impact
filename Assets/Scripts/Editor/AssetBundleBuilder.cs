using GenBall.BattleSystem.Weapons;
using GenBall.BattleSystem.Weapons.Accessory;
using GenBall.BattleSystem.Weapons.Factory;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Yueyn.Editor
{
    /// <summary>
    /// AssetBundle构建工具
    /// 提供菜单项来构建AssetBundle
    /// </summary>
    public class AssetBundleBuilder
    {
        // 构建输出路径
        private static string OutputPath => Path.Combine(Application.streamingAssetsPath, "AssetBundles");

        [MenuItem("Tools/AssetBundle/Build AssetBundles (Current Platform)")]
        public static void BuildAssetBundles()
        {
            BuildTarget buildTarget = EditorUserBuildSettings.activeBuildTarget;
            BuildAssetBundlesForPlatform(buildTarget);
        }

        [MenuItem("Tools/AssetBundle/Build AssetBundles (Windows)")]
        public static void BuildAssetBundlesWindows()
        {
            BuildAssetBundlesForPlatform(BuildTarget.StandaloneWindows64);
        }

        [MenuItem("Tools/AssetBundle/Build Windows Player with Bundles")]
        public static void BuildWindowsPlayer()
        {
            var path = EditorUtility.SaveFilePanel("Build Windows Player", "", "GenBall", "exe");
            if (!string.IsNullOrEmpty(path))
                BuildWindowsPlayerTo(path);
        }

        public static void BuildRelayPlayer() => BuildWindowsPlayerTo("Builds/RelayRange/GenBall.exe");

        public static void BuildRelaySmoke() =>
            BuildWindowsPlayerTo("Builds/RelaySmoke/GenBall.exe", "GENBALL_RELAY_SMOKE");

        public static string ValidateLoadout(EvolutionConfig evolution, System.Func<string, GameObject> prefab)
        {
            var error = LoadoutCatalog.Validate(LoadoutCatalog.Modules);
            if (error != null) return error;
            if (!evolution || evolution.stageConfigs == null || evolution.stageConfigs.Count != 3)
                return $"缺少枪械阶段 {EvolutionSystem.ConfigPath}";
            var bullets = AssetDatabase.LoadAssetAtPath<GenBall.Framework.Config.BulletConfigCollection>(
                "Assets/Resources/Configs/BulletConfigCollection.asset");
            var ids = new System.Collections.Generic.HashSet<WeaponId>();
            int previous = -1;
            foreach (var stage in evolution.stageConfigs)
            {
                if (stage == null || !System.Enum.IsDefined(typeof(WeaponId), stage.weaponId) ||
                    !ids.Add(stage.weaponId) || string.IsNullOrWhiteSpace(stage.displayName) ||
                    stage.needKillPoints <= previous || (previous < 0 && stage.needKillPoints != 0))
                    return "枪械编号、名称或进化门槛无效";
                previous = stage.needKillPoints;
            }
            var alt = evolution.shotgun;
            if (evolution.stageConfigs[0].weaponId != WeaponId.Pistol ||
                evolution.stageConfigs[1].weaponId != WeaponId.Rifle ||
                evolution.stageConfigs[2].weaponId != WeaponId.PulseCannon ||
                alt == null || alt.weaponId != WeaponId.Shotgun || string.IsNullOrWhiteSpace(alt.displayName) ||
                alt.needKillPoints != evolution.stageConfigs[1].needKillPoints)
                return "默认进化路线或二阶霰弹枪配置无效";
            foreach (var stage in evolution.stageConfigs.Append(alt))
            {
                if (stage.maxLoad != LoadoutCatalog.Budget) return "共用配件的阶段负载必须一致";
                var path = WeaponEntityFactory.PrefabPath(stage.weaponId);
                var gun = prefab(path);
                if (!WeaponEntityFactory.Usable(stage.weaponId, gun, bullets)) return $"枪械、装配或子弹资源无效 {path}";
            }
            var stack = LoadoutCatalog.StackGun;
            var casing = prefab(stack.PrefabPath);
            if (!casing || !casing.transform.Find(stack.ModelPath)) return $"缺少匣纳模型 {stack.PrefabPath}";
            if (!AssetDatabase.LoadAssetAtPath<Sprite>(stack.IconResourcePath)) return $"缺少匣纳图标 {stack.IconResourcePath}";
            return null;
        }

        public static void BuildWindowsPlayerTo(string path, params string[] defines)
        {
            var route = GenBall.Map.RelayRoute.Sunrise;
            if (!route) throw new BuildFailedException("缺少 Resources/Configs/SunriseRoute");
            if (route.Validate() is { } invalid) throw new BuildFailedException($"SunriseRoute: {invalid}");
            var error = ValidateLoadout(AssetDatabase.LoadAssetAtPath<EvolutionConfig>(EvolutionSystem.ConfigPath),
                AssetDatabase.LoadAssetAtPath<GameObject>);
            if (error != null) throw new BuildFailedException(error);
            const BuildTarget target = BuildTarget.StandaloneWindows64;
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.FirstOrDefault() != "Assets/Scenes/Launcher.unity" ||
                !scenes.Contains("Assets/Scenes/YueynTestMap.unity") ||
                !scenes.Contains("Assets/Scenes/RelayRange.unity"))
                throw new BuildFailedException("Enable Launcher first, then YueynTestMap and RelayRange in Build Settings.");

            // Unity may still report a successful player build with a broken shader.
            foreach (var guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets" }))
            {
                var shaderPath = AssetDatabase.GUIDToAssetPath(guid);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
                if (shader && ShaderUtil.ShaderHasError(shader))
                    throw new BuildFailedException($"Fix shader errors before building: {shaderPath}");
            }

            var manifestPath = BuildAssetBundlesForPlatform(target);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                target = target,
                scenes = scenes,
                locationPathName = path,
                extraScriptingDefines = defines,
                assetBundleManifestPath = manifestPath
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Windows build {report.summary.result}: {report.summary.totalErrors} errors");

            Debug.Log($"[AssetBundleBuilder] Windows player built: {path}");
        }

        [MenuItem("Tools/AssetBundle/Build AssetBundles (Android)")]
        public static void BuildAssetBundlesAndroid()
        {
            BuildAssetBundlesForPlatform(BuildTarget.Android);
        }

        [MenuItem("Tools/AssetBundle/Build AssetBundles (iOS)")]
        public static void BuildAssetBundlesiOS()
        {
            BuildAssetBundlesForPlatform(BuildTarget.iOS);
        }

        [MenuItem("Tools/AssetBundle/Clear AssetBundles")]
        public static void ClearAssetBundles()
        {
            if (Directory.Exists(OutputPath))
            {
                Directory.Delete(OutputPath, true);
                Debug.Log($"[AssetBundleBuilder] Cleared AssetBundles at: {OutputPath}");
            }

            AssetDatabase.Refresh();
        }

        [MenuItem("Tools/AssetBundle/Open Output Folder")]
        public static void OpenOutputFolder()
        {
            if (!Directory.Exists(OutputPath))
            {
                Directory.CreateDirectory(OutputPath);
            }

            EditorUtility.RevealInFinder(OutputPath);
        }

        /// <summary>
        /// 为指定平台构建AssetBundle
        /// </summary>
        private static string BuildAssetBundlesForPlatform(BuildTarget buildTarget)
        {
            // 获取平台名称
            string platformName = GetPlatformName(buildTarget);
            string platformOutputPath = Path.Combine(OutputPath, platformName);

            // 创建输出目录
            if (!Directory.Exists(platformOutputPath))
            {
                Directory.CreateDirectory(platformOutputPath);
            }

            Debug.Log($"[AssetBundleBuilder] Building AssetBundles for {platformName}...");
            Debug.Log($"[AssetBundleBuilder] Output path: {platformOutputPath}");

            var manifest = BuildPipeline.BuildAssetBundles(
                platformOutputPath,
                BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode,
                buildTarget
            );
            if (manifest == null)
                throw new BuildFailedException($"AssetBundle build failed for {platformName}");

            // Runtime resolves paths by the first directory below Assets/AssetBundles.
            // Check the emitted files as the editor can load unbundled assets directly.
            foreach (var folder in new[] { "UI", "Common", "Config" })
                VerifyBundle(platformOutputPath, manifest, folder);

            Debug.Log($"[AssetBundleBuilder] Build completed for {platformName}");

            // 刷新AssetDatabase
            AssetDatabase.Refresh();

            // 显示构建结果
            ShowBuildResult(platformOutputPath);
            return Path.Combine(platformOutputPath, platformName + ".manifest");
        }

        private static void VerifyBundle(string output, AssetBundleManifest manifest, string folder)
        {
            string name = folder.ToLowerInvariant();
            if (!manifest.GetAllAssetBundles().Contains(name))
                throw new BuildFailedException($"Missing bundle {name} in manifest.");

            var bundle = AssetBundle.LoadFromFile(Path.Combine(output, name));
            if (bundle == null)
                throw new BuildFailedException($"Cannot open bundle {name}.");
            try
            {
                var paths = new System.Collections.Generic.HashSet<string>(
                    bundle.GetAllAssetNames(), System.StringComparer.OrdinalIgnoreCase);
                foreach (var guid in AssetDatabase.FindAssets("", new[] { "Assets/AssetBundles/" + folder }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (AssetDatabase.IsValidFolder(path) || path.EndsWith(".cs")) continue;
                    if (!paths.Contains(path))
                        throw new BuildFailedException($"Missing {path} in {name}. Check AssetBundle labels.");
                }
            }
            finally
            {
                bundle.Unload(true);
            }
        }

        /// <summary>
        /// 获取平台名称
        /// </summary>
        private static string GetPlatformName(BuildTarget buildTarget)
        {
            switch (buildTarget)
            {
                case BuildTarget.StandaloneWindows:
                case BuildTarget.StandaloneWindows64:
                    return "StandaloneWindows64";
                case BuildTarget.Android:
                    return "Android";
                case BuildTarget.iOS:
                    return "iOS";
                case BuildTarget.StandaloneOSX:
                    return "StandaloneOSX";
                case BuildTarget.StandaloneLinux64:
                    return "StandaloneLinux64";
                default:
                    return buildTarget.ToString();
            }
        }

        /// <summary>
        /// 显示构建结果
        /// </summary>
        private static void ShowBuildResult(string outputPath)
        {
            if (!Directory.Exists(outputPath))
            {
                Debug.LogError($"[AssetBundleBuilder] Output path not found: {outputPath}");
                return;
            }

            // 统计构建的Bundle数量
            string[] bundles = Directory.GetFiles(outputPath, "*", SearchOption.TopDirectoryOnly);
            int bundleCount = 0;
            long totalSize = 0;

            foreach (string bundle in bundles)
            {
                // 排除.manifest文件和主manifest
                if (!bundle.EndsWith(".manifest") && !bundle.EndsWith(".meta"))
                {
                    FileInfo fileInfo = new FileInfo(bundle);
                    bundleCount++;
                    totalSize += fileInfo.Length;
                }
            }

            Debug.Log($"[AssetBundleBuilder] Built {bundleCount} bundles, Total size: {FormatBytes(totalSize)}");
        }

        /// <summary>
        /// 格式化字节大小
        /// </summary>
        private static string FormatBytes(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB" };
            double len = bytes;
            int order = 0;

            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }

            return $"{len:0.##} {sizes[order]}";
        }
    }
}
