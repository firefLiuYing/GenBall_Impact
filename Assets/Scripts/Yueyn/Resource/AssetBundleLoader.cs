using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Yueyn.Resource
{
    /// <summary>
    /// AssetBundle加载器
    /// 负责AB包的加载、卸载、依赖管理和引用计数
    /// </summary>
    public class AssetBundleLoader
    {
        // AB包缓存
        private Dictionary<string, AssetBundle> _loadedBundles = new Dictionary<string, AssetBundle>();

        // 引用计数
        private Dictionary<string, int> _referenceCount = new Dictionary<string, int>();

        // 依赖关系缓存
        private Dictionary<string, string[]> _dependencies = new Dictionary<string, string[]>();

        // 主Manifest
        private AssetBundleManifest _manifest;

        // AB包根路径
        private string _bundleRootPath;

        /// <summary>
        /// 初始化
        /// </summary>
        public bool Initialize(string bundleRootPath)
        {
            _bundleRootPath = bundleRootPath;

            // 获取平台名称（主manifest文件名）
            string platformName = System.IO.Path.GetFileName(_bundleRootPath);
            string manifestPath = System.IO.Path.Combine(_bundleRootPath, platformName);

            if (!System.IO.File.Exists(manifestPath))
            {
                Debug.LogError($"[AssetBundleLoader] Manifest not found at: {manifestPath}");
                Debug.LogError($"[AssetBundleLoader] Bundle root path: {_bundleRootPath}");
                return false;
            }

            AssetBundle manifestBundle = AssetBundle.LoadFromFile(manifestPath);
            if (manifestBundle == null)
            {
                Debug.LogError($"[AssetBundleLoader] Failed to load manifest bundle from: {manifestPath}");
                return false;
            }

            _manifest = manifestBundle.LoadAsset<AssetBundleManifest>("AssetBundleManifest");
            manifestBundle.Unload(false);

            if (_manifest == null)
            {
                Debug.LogError($"[AssetBundleLoader] Failed to load AssetBundleManifest");
                return false;
            }

            Debug.Log($"[AssetBundleLoader] Initialized with root path: {_bundleRootPath}");
            Debug.Log($"[AssetBundleLoader] Manifest file: {manifestPath}");
            return true;
        }

        /// <summary>
        /// 同步加载AB包（含依赖）
        /// </summary>
        public AssetBundle LoadBundle(string bundleName, bool loadDependencies = true)
        {
            if (string.IsNullOrEmpty(bundleName) || !_manifest) return null;
            var dependencies = DependenciesToAcquire(bundleName, loadDependencies);
            for (int i = 0; i < dependencies.Length; i++)
            {
                if (AcquireFile(dependencies[i]) != null) continue;
                ReleaseDependencies(dependencies, i);
                return null;
            }

            return FinishLoad(bundleName, dependencies);
        }

        public IEnumerator LoadBundleAsync(string bundleName, Action<AssetBundle> onComplete, bool loadDependencies = true)
        {
            if (string.IsNullOrEmpty(bundleName) || !_manifest)
            {
                onComplete?.Invoke(null);
                yield break;
            }

            var dependencies = DependenciesToAcquire(bundleName, loadDependencies);
            for (int i = 0; i < dependencies.Length; i++)
            {
                var request = BeginRead(dependencies[i]);
                if (request != null) yield return request;
                if (AcquireFile(dependencies[i]) != null) continue;
                ReleaseDependencies(dependencies, i);
                onComplete?.Invoke(null);
                yield break;
            }

            var main = BeginRead(bundleName);
            if (main != null) yield return main;
            var bundle = FinishLoad(bundleName, dependencies);
            onComplete?.Invoke(bundle);
        }

        // GetAllDependencies already includes indirect dependencies. Hold one reference
        // per file for the lifetime of the parent, without recursing over the graph.
        private string[] DependenciesToAcquire(string name, bool loadDependencies) =>
            loadDependencies && !_dependencies.ContainsKey(name)
                ? _manifest.GetAllDependencies(name)
                : Array.Empty<string>();

        private AssetBundle FinishLoad(string name, string[] dependencies)
        {
            var bundle = AcquireFile(name);
            // Another caller can have finished loading this bundle while we waited.
            if (bundle == null || _dependencies.ContainsKey(name))
                ReleaseDependencies(dependencies, dependencies.Length);
            else if (dependencies.Length > 0)
                _dependencies.Add(name, dependencies);
            return bundle;
        }

        private readonly Dictionary<string, AssetBundleCreateRequest> _pending = new();

        private AssetBundleCreateRequest BeginRead(string name)
        {
            if (_loadedBundles.ContainsKey(name)) return null;
            if (_pending.TryGetValue(name, out var request)) return request;
            var path = System.IO.Path.Combine(_bundleRootPath, name);
            if (!System.IO.File.Exists(path)) return null;
            request = AssetBundle.LoadFromFileAsync(path);
            _pending.Add(name, request);
            return request;
        }

        private AssetBundle AcquireFile(string name)
        {
            if (_loadedBundles.TryGetValue(name, out var bundle))
            {
                _referenceCount[name]++;
                return bundle;
            }

            if (_pending.TryGetValue(name, out var request))
            {
                // A synchronous caller may join an outstanding asynchronous read.
                bundle = request.assetBundle;
                _pending.Remove(name);
            }
            else
            {
                var path = System.IO.Path.Combine(_bundleRootPath, name);
                if (System.IO.File.Exists(path)) bundle = AssetBundle.LoadFromFile(path);
            }
            if (bundle == null)
            {
                Debug.LogError($"[AssetBundleLoader] Cannot load bundle '{name}' from {_bundleRootPath}");
                return null;
            }
            _loadedBundles.Add(name, bundle);
            _referenceCount.Add(name, 1);
            Debug.Log($"[AssetBundleLoader] Loaded bundle: {name}");
            return bundle;
        }

        private void ReleaseDependencies(string[] names, int acquired, bool unloadAssets = false)
        {
            for (int i = acquired - 1; i >= 0; i--)
                UnloadBundle(names[i], unloadAssets);
        }

        public void UnloadBundle(string bundleName, bool unloadAllLoadedObjects = false)
        {
            if (string.IsNullOrEmpty(bundleName) || !_loadedBundles.TryGetValue(bundleName, out var bundle))
                return;
            if (--_referenceCount[bundleName] > 0) return;

            bundle.Unload(unloadAllLoadedObjects);
            _loadedBundles.Remove(bundleName);
            _referenceCount.Remove(bundleName);
            if (_dependencies.TryGetValue(bundleName, out var dependencies))
            {
                _dependencies.Remove(bundleName);
                ReleaseDependencies(dependencies, dependencies.Length, unloadAllLoadedObjects);
            }
        }

        /// <summary>
        /// 从已加载的Bundle中同步加载资源
        /// </summary>
        public T LoadAsset<T>(string bundleName, string assetName) where T : UnityEngine.Object
        {
            if (!_loadedBundles.ContainsKey(bundleName))
            {
                Debug.LogError($"[AssetBundleLoader] Bundle not loaded: {bundleName}");
                return null;
            }

            Debug.Log($"[AssetBundleLoader] Loading asset: {assetName} from bundle: {bundleName}");

            // 先尝试直接加载
            T asset = _loadedBundles[bundleName].LoadAsset<T>(assetName);

            if (asset == null)
            {
                // 如果失败，列出bundle中所有资源
                string[] allAssets = _loadedBundles[bundleName].GetAllAssetNames();
                Debug.LogError($"[AssetBundleLoader] Asset not found: {assetName} in bundle {bundleName}");
                Debug.LogError($"[AssetBundleLoader] Available assets in bundle ({allAssets.Length}):");
                foreach (string availableAsset in allAssets)
                {
                    Debug.LogError($"  - {availableAsset}");
                }
            }

            return asset;
        }

        /// <summary>
        /// 从已加载的Bundle中异步加载资源
        /// </summary>
        public IEnumerator LoadAssetAsync<T>(string bundleName, string assetName, Action<T> onComplete) where T : UnityEngine.Object
        {
            if (!_loadedBundles.ContainsKey(bundleName))
            {
                Debug.LogError($"[AssetBundleLoader] Bundle not loaded: {bundleName}");
                onComplete?.Invoke(null);
                yield break;
            }

            AssetBundleRequest request = _loadedBundles[bundleName].LoadAssetAsync<T>(assetName);
            yield return request;

            if (request.asset == null)
            {
                Debug.LogError($"[AssetBundleLoader] Asset not found: {assetName} in bundle {bundleName}");
                onComplete?.Invoke(null);
            }
            else
            {
                onComplete?.Invoke(request.asset as T);
            }
        }

        /// <summary>
        /// 清理所有已加载的Bundle
        /// </summary>
        public void UnloadAll(bool unloadAllLoadedObjects = false)
        {
            foreach (var bundle in _loadedBundles.Values)
            {
                bundle.Unload(unloadAllLoadedObjects);
            }

            _loadedBundles.Clear();
            _referenceCount.Clear();
            _dependencies.Clear();

            Debug.Log("[AssetBundleLoader] Unloaded all bundles");
        }
    }
}
