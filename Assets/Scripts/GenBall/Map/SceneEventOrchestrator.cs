using GenBall.Enemy;
using GenBall.Enemy.AI;
using GenBall.Event.Params;
using UnityEngine;
using Yueyn.Event;
using Yueyn.Resource;
using Object = UnityEngine.Object;

namespace GenBall.Map
{
    /// <summary>
    /// Bridges placed events (fired by triggers) to behavior systems.
    /// Manages event subscriptions scoped to the current scene.
    ///
    /// Created by SceneExecutorSystemDefault per scene setup, cleaned up on scene unload.
    /// To add a new event→behavior mapping, add a Subscribe line in RegisterAll()
    /// and a matching handler method.
    /// </summary>
    public class SceneEventOrchestrator
    {
        public const int SpawnEnemyId = 6001;
        private readonly System.Action<SpawnEnemyParams> _onSpawnEnemy;

        public SceneEventOrchestrator()
        {
            _onSpawnEnemy = HandleSpawnEnemy;
        }

        public void RegisterAll()
        {
            CEventRouter.Instance.Subscribe(SpawnEnemyId, _onSpawnEnemy);
            Debug.Log("[SceneEventOrchestrator] Registered.");
        }

        public void UnregisterAll()
        {
            CEventRouter.Instance.Unsubscribe(SpawnEnemyId, _onSpawnEnemy);
            Debug.Log("[SceneEventOrchestrator] Unregistered.");
        }

        // ── Handlers ──────────────────────────────────────────────

        private static void HandleSpawnEnemy(SpawnEnemyParams p) => SpawnEnemy(p);

        internal static GameObject SpawnEnemy(SpawnEnemyParams p, System.Action<GameObject, int> onKill = null,
            OrbisKind kind = OrbisKind.Blue)
        {
            var error = p == null ? "缺少刷怪参数。" : p.Validate();
            if (error != null)
            {
                Debug.LogWarning($"[Orchestrator] 跳过刷怪。{error}");
                return null;
            }

            EnemyPrefabRegistry.TryGetPath(p.enemyType, out var path);
            var prefab = CResourceManager.Instance.LoadForScene<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[Orchestrator] Prefab not found: {path}");
                return null;
            }

            var go = Object.Instantiate(prefab, p.spawnPosition, p.spawnRotation);
            go.name = $"[Orchestrator] {p.enemyType}";

            var configRef = go.GetComponent<EnemyConfigReference>();
            var config = configRef?.Config ?? ScriptableObject.CreateInstance<EnemyConfigSo>();
            var aiConfig = configRef?.AiConfig;

            try
            {
                EnemyEntityFactory.AssembleEnemy(go, config, aiConfig, p.detectRadius, p.patrolRadius, onKill, kind);
            }
            catch
            {
                go.SetActive(false);
                Object.Destroy(go);
                throw;
            }

            Debug.Log($"[Orchestrator] Spawned {p.enemyType} at {p.spawnPosition}");
            return go;
        }
    }
}
