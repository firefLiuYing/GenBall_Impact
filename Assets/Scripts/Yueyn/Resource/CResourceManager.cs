using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Yueyn.Utils;

namespace Yueyn.Resource
{
    /// <summary>
    /// 资源管理器（新体系基建）
    /// C 前缀用于避免与旧体系 ResourceManager 命名冲突
    /// </summary>
    public class CResourceManager : Singleton<CResourceManager>
    {
        private IResourceHelper _helper;
        private readonly Dictionary<Scene, Dictionary<(string path, Type type), UnityEngine.Object>> _scenes = new();

        protected override void Init()
        {
            // 初始化逻辑（如果需要）
            Debug.Log("[ResourceManager] Initialized");
        }

        /// <summary>
        /// 设置资源加载助手（在 FrameworkDefault 中调用）
        /// </summary>
        public void SetHelper(IResourceHelper helper)
        {
            if (ReferenceEquals(_helper, helper)) return;
            foreach (var scene in new List<Scene>(_scenes.Keys)) ReleaseScene(scene);
            _helper = helper;
        }

        /// <summary>
        /// Borrow an asset for the active scene. Multiple spawns share one acquisition.
        /// Do not call Unload for this path on behalf of individual instances.
        /// Use LoadSync with a matching Unload for persistent UI and global configs.
        /// </summary>
        public T LoadForScene<T>(string path) where T : UnityEngine.Object
        {
            var scene = SceneManager.GetActiveScene();
            var key = (path, typeof(T));
            if (_scenes.TryGetValue(scene, out var assets) && assets.TryGetValue(key, out var cached))
            {
                if (cached) return (T)cached;
                assets.Remove(key);
                _helper.Unload(path);
            }

            var asset = LoadSync<T>(path);
            if (!asset) return null;
            if (assets == null)
            {
                if (_scenes.Count == 0) SceneManager.sceneUnloaded += ReleaseScene;
                assets = new Dictionary<(string, Type), UnityEngine.Object>();
                _scenes.Add(scene, assets);
            }
            assets.Add(key, asset);
            return asset;
        }

        private void ReleaseScene(Scene scene)
        {
            if (!_scenes.TryGetValue(scene, out var assets)) return;
            _scenes.Remove(scene);
            if (_scenes.Count == 0) SceneManager.sceneUnloaded -= ReleaseScene;
            foreach (var key in assets.Keys) _helper.Unload(key.path);
        }

        /// <summary>
        /// 异步加载资源
        /// </summary>
        public void Load(string path, Action<object> onLoadSuccess, Action<string> onLoadFailed)
        {
            if (_helper == null)
            {
                Debug.LogError("[CResourceManager] Helper is not set!");
                onLoadFailed?.Invoke("Helper is not set");
                return;
            }
            _helper.Load(path, onLoadSuccess, onLoadFailed);
        }

        /// <summary>
        /// 异步加载资源（带进度）
        /// </summary>
        public void Load(string path, Action<object> onLoadSuccess, Action<string> onLoadFailed, Action<float> onProgress)
        {
            if (_helper == null)
            {
                Debug.LogError("[CResourceManager] Helper is not set!");
                onLoadFailed?.Invoke("Helper is not set");
                return;
            }
            _helper.Load(path, onLoadSuccess, onLoadFailed, onProgress);
        }

        /// <summary>
        /// 同步加载资源
        /// </summary>
        public T LoadSync<T>(string path) where T : UnityEngine.Object
        {
            if (_helper == null)
            {
                Debug.LogError("[CResourceManager] Helper is not set!");
                return null;
            }
            return _helper.LoadSync<T>(path);
        }

        /// <summary>
        /// 卸载资源
        /// </summary>
        public void Unload(string path, bool unloadAllLoadedObjects = false)
        {
            if (_helper == null)
            {
                Debug.LogError("[CResourceManager] Helper is not set!");
                return;
            }
            _helper.Unload(path, unloadAllLoadedObjects);
        }
    }
}
