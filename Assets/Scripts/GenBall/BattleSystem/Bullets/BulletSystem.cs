using System.Collections.Generic;
using GenBall.BattleSystem.Buff;
using GenBall.Framework.Config;
using JetBrains.Annotations;
using UnityEngine;
using UnityEngine.SceneManagement;
using Yueyn.Base.ReferencePool;
using Yueyn.Main;

namespace GenBall.BattleSystem.Bullets
{
    /// <summary>
    /// Bullet system implementation. Manages bullet creation, pooling, and lifecycle.
    /// BulletInstance is pooled via internal Stack. BulletVisual is GameObject-pooled via a secondary pool.
    /// </summary>
    public class BulletSystem : IBulletSystem
    {
        private const int PoolCapacity = 200;
        private Stack<BulletInstance> _bulletPool;
        private readonly Dictionary<int, BulletInstance> _active = new();
        private readonly Dictionary<(Scene scene, GameObject prefab), Stack<BulletVisual>> _visuals = new();
        public int ActiveCount => _active.Count;
#if GENBALL_RELAY_SMOKE
        internal event System.Action<BulletFireParams> Fired;
#endif

        public void Init()
        {
            if (_bulletPool != null) return;
            _bulletPool = new Stack<BulletInstance>(PoolCapacity);
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            Debug.Log("[BulletSystem] Initialized bullet pool");
        }

        public void UnInit()
        {
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            foreach (var shot in new List<BulletInstance>(_active.Values)) shot.Recycle();
            foreach (var pool in _visuals.Values)
                foreach (var visual in pool) DestroyVisual(visual);
            _visuals.Clear();
            _bulletPool = null;
        }

        // ======== New API ========

        public void FireBullet(BulletFireParams fireParams)
        {
            // Look up bullet config
            var configProvider = SystemRepository.Instance.GetSystem<IConfigProvider>();
            var configCollection = configProvider?.GetConfig<BulletConfigCollection>();
            var config = configCollection?.Get(fireParams.ConfigId);

            if (config == null)
            {
                Debug.LogError($"[BulletSystem] BulletConfig '{fireParams.ConfigId}' not found");
                return;
            }

            // Get BulletInstance from pool
            BulletInstance bullet;
            if (_bulletPool.Count > 0)
                bullet = _bulletPool.Pop();
            else
                bullet = new BulletInstance();

            // Get or create BulletVisual
            var visual = GetVisual(SceneManager.GetActiveScene(), config.VisualPrefab, fireParams.VisualOrigin);

            // Initialize bullet with return-to-pool callback
            bullet.Init(fireParams, config, visual, ReturnToPool);
            _active.Add(bullet.Id, bullet);
#if GENBALL_RELAY_SMOKE
            Fired?.Invoke(fireParams);
#endif

            // Fire buff callbacks on source
            var sourceBuffContainer = fireParams.Source?.GetComponent<IBuffContainer>();
            if (sourceBuffContainer != null)
            {
                sourceBuffContainer.GetBuffs<ITriggerBeforeFireBullet>(out var beforeFireBuffs);
                foreach (var buff in beforeFireBuffs)
                {
                    buff.TriggerBeforeFireBullet(null); // Legacy compat — BulletLaunchInfo may be null
                }
                beforeFireBuffs.ReleaseBuffList();

                sourceBuffContainer.GetBuffs<ITriggerAfterFireBullet>(out var afterFireBuffs);
                foreach (var buff in afterFireBuffs)
                {
                    buff.TriggerAfterFireBullet(null);
                }
                afterFireBuffs.ReleaseBuffList();
            }

            // Bullet buffs (bullet itself implements IBuffContainer? For now, skip — BulletInstance is not IBuffContainer.
            // If needed later, add IBuffContainer to BulletInstance.)
        }

        public void RecycleBullet(int bulletId)
        {
            if (_active.TryGetValue(bulletId, out var shot)) shot.Recycle();
        }

        private void ReturnToPool(BulletInstance bullet)
        {
            if (!_active.Remove(bullet.Id)) return;
            if (bullet.Visual)
            {
                var key = (bullet.Scene, bullet.Config.VisualPrefab);
                if (!_visuals.TryGetValue(key, out var pool))
                    _visuals.Add(key, pool = new Stack<BulletVisual>());
                if (pool.Count < PoolCapacity) pool.Push(bullet.Visual);
                else DestroyVisual(bullet.Visual);
            }
            if (_bulletPool != null && _bulletPool.Count < PoolCapacity)
            {
                _bulletPool.Push(bullet);
            }
        }

        // ======== Legacy API (backward compat) ========

        public void FireBullet([NotNull] BulletLaunchInfo info)
        {
            if (info == null) return;

            var bulletState = info.Model.Id.Create();
            bulletState.Init(info);
            var sourceBuffContainer = info.Source?.GetComponent<IBuffContainer>();
            if (sourceBuffContainer != null)
            {
                sourceBuffContainer.GetBuffs<ITriggerBeforeFireBullet>(out var beforeFireBuffs);
                foreach (var beforeFireBuff in beforeFireBuffs)
                {
                    beforeFireBuff.TriggerBeforeFireBullet(info);
                }
                beforeFireBuffs.ReleaseBuffList();
            }

            bulletState.GetBuffs<ITriggerBeforeBulletBeFired>(out var beforeBulletBeFiredBuffs);
            foreach (var beforeBulletBeFiredBuff in beforeBulletBeFiredBuffs)
            {
                beforeBulletBeFiredBuff.TriggerBeforeBulletBeFired(info);
            }
            beforeBulletBeFiredBuffs.ReleaseBuffList();

            bulletState.Fire();

            if (sourceBuffContainer != null)
            {
                sourceBuffContainer.GetBuffs<ITriggerAfterFireBullet>(out var afterFireBulletBuffs);
                foreach (var afterFireBulletBuff in afterFireBulletBuffs)
                {
                    afterFireBulletBuff.TriggerAfterFireBullet(info);
                }
                afterFireBulletBuffs.ReleaseBuffList();
            }

            bulletState.GetBuffs<ITriggerAfterBulletBeFired>(out var afterBulletBeFiredBuffs);
            foreach (var afterBulletBeFiredBuff in afterBulletBeFiredBuffs)
            {
                afterBulletBeFiredBuff.TriggerAfterBulletBeFired(info);
            }
            afterBulletBeFiredBuffs.ReleaseBuffList();

            ReferencePool.Release(info);
        }

        public void RecycleBullet(BulletState bulletState)
        {
            if (bulletState != null)
                Object.Destroy(bulletState.gameObject);
        }

        // Visuals from a different prefab or additive scene cannot be reused here.
        private BulletVisual GetVisual(Scene scene, GameObject prefab, Vector3 position)
        {
            if (!prefab) return null; // Logic-only bullets need no empty GameObject.
            if (_visuals.TryGetValue((scene, prefab), out var pool))
            {
                while (pool.Count > 0)
                {
                    var visual = pool.Pop();
                    if (!visual) continue;
                    visual.transform.SetPositionAndRotation(position, Quaternion.identity);
                    visual.OnPoolSpawn();
                    return visual;
                }
            }
            var go = Object.Instantiate(prefab, position, Quaternion.identity);
            return go.GetComponent<BulletVisual>() ?? go.AddComponent<BulletVisual>();
        }

        private void OnSceneUnloaded(Scene scene)
        {
            // Unity has destroyed the views, but the pure C# updates still need removal.
            foreach (var shot in new List<BulletInstance>(_active.Values))
                if (shot.Scene == scene) shot.Recycle();
            foreach (var key in new List<(Scene scene, GameObject prefab)>(_visuals.Keys))
                if (key.scene == scene) _visuals.Remove(key);
        }

        private static void DestroyVisual(BulletVisual visual)
        {
            if (!visual) return;
#if UNITY_EDITOR
            if (!Application.isPlaying) { Object.DestroyImmediate(visual.gameObject); return; }
#endif
            Object.Destroy(visual.gameObject);
        }
    }

    // ======== Legacy BulletLaunchInfo (kept for backward compat) ========

    public class BulletLaunchInfo : IReference
    {
        public GameObject Source;
        public BulletModel Model;
        public Vector3 LogicSpawnPoint;
        public Vector3 RendererSpawnPoint;
        public Vector3 SpawnDirection;

        public static BulletLaunchInfo Create(BulletModel model, Vector3 logicSpawnPoint, Vector3 rendererSpawnPoint, Vector3 spawnDirection, GameObject source = null)
        {
            var info = ReferencePool.Acquire<BulletLaunchInfo>();
            info.Source = source;
            info.Model = model;
            info.LogicSpawnPoint = logicSpawnPoint;
            info.RendererSpawnPoint = rendererSpawnPoint;
            info.SpawnDirection = spawnDirection;
            return info;
        }

        public void Clear()
        {
            Source = null;
            LogicSpawnPoint = Vector3.zero;
            RendererSpawnPoint = Vector3.zero;
            SpawnDirection = Vector3.zero;
        }
    }
}
