using System.Reflection;
using GenBall.BattleSystem.Executors;
using GenBall.BattleSystem.Framework;
using GenBall.Enemy;
using GenBall.Enemy.Detect;
using GenBall.Event.Params;
using GenBall.Framework.Entity;
using GenBall.Map.EnemyUnitConfig;
using GenBall.Procedure.Execute;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Yueyn.Main;

namespace GenBall.Map.Editor
{
    public sealed class EnemySpawnTests
    {
        private const string Placeholder = "Assets/MapEditorPrefabs/Enemies/Placeholders/NormalOrbis.prefab";
        private GameObject _root;
        private readonly Vector3 _origin = new Vector3(810, 900, 1000);

        [SetUp]
        public void SetUp()
        {
            SystemRepository.Instance.RegisterSystem<IEntityUpdateSystem>(new EntityUpdateSystem());
            _root = new GameObject("Enemy spawn test");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            SystemRepository.Instance.UnregisterSystem<IEntityUpdateSystem>();
        }

        [Test]
        public void PlaceholderToLaunch_PreservesInstanceSettings()
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Placeholder), _root.transform);
            var enemy = go.GetComponent<NormalOrbisUnitConfig>();
            Assert.That(enemy, Is.Not.Null, "占位 prefab 的脚本绑定已失效");
            go.transform.position = _origin;
            var so = new SerializedObject(enemy);
            so.FindProperty("patrolRadius").floatValue = 2f;
            so.FindProperty("detectRadius").floatValue = 19f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var scene = ScriptableObject.CreateInstance<SceneConfigCollection>();
            MapModel map = null;
            try
            {
                var data = (EnemySpawnData)((IScenePlaceable)enemy).BakeToConfigData();
                scene.scenes.Add(new SceneConfigEntry { enemySpawns = { data } });
                var convert = typeof(LoadSceneState).GetMethod("ConvertToMapModel", BindingFlags.Static | BindingFlags.NonPublic);
                map = (MapModel)convert.Invoke(null, new object[] { scene });
                var p = map.scenes[0].enemyUnits[0].ToSpawnParams();
                Assert.That(p.Validate(), Is.Null);
                Assert.That(p.patrolRadius, Is.EqualTo(2));
                Assert.That(p.detectRadius, Is.EqualTo(19));
                Assert.That(p.spawnPosition, Is.EqualTo(_origin));
            }
            finally
            {
                if (map) Object.DestroyImmediate(map);
                Object.DestroyImmediate(scene);
            }
        }

        [TestCase(-1f, 10f, 0)]
        [TestCase(5f, 0f, 0)]
        [TestCase(float.NaN, 10f, 0)]
        [TestCase(5f, 10f, 1)]
        public void InvalidSpawn_GivesActionableError(float patrol, float detect, int behavior)
        {
            var p = new SpawnEnemyParams { patrolRadius = patrol, detectRadius = detect, aiBehavior = behavior };
            Assert.That(p.Validate(), Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void SharedPrefab_PerInstanceDetectionAndPatrol_AreIndependent()
        {
            Assert.That(EnemyPrefabRegistry.TryGetPath("NormalOrbis", out var path), Is.True);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var shared = prefab.GetComponent<EnemyConfigReference>().Config;
            var originalDetection = shared.detectRange;
            var stationary = Spawn(prefab, 3, 0);
            var roamer = Spawn(prefab, 21, 4);
            Assert.That(shared.detectRange, Is.EqualTo(originalDetection));
            Assert.That(roamer.Get<EnemyDecisionLayer>().PatrolOrigin, Is.EqualTo(_origin));
            stationary.Get<EnemyDecisionLayer>().LogicUpdate(.02f);
            Assert.That(stationary.Get<EnemyJumpMoveExecutor>().Velocity, Is.EqualTo(Vector3.zero));
            roamer.transform.position = _origin + Vector3.right * 10;
            roamer.Get<EnemyDecisionLayer>().LogicUpdate(.02f);
            Assert.That(roamer.Get<EnemyJumpMoveExecutor>().Velocity.x, Is.LessThan(0));

            var player = new GameObject("Player");
            player.transform.SetParent(_root.transform);
            player.transform.position = _origin + Vector3.forward * 18;
            player.layer = LayerMask.NameToLayer("Player");
            player.AddComponent<BattleEntity>();
            player.AddComponent<CapsuleCollider>();
            roamer.transform.position = _origin;
            Physics.SyncTransforms();
            var near = stationary.Get<EnemyDetector>();
            var far = roamer.Get<EnemyDetector>();
            near.LogicUpdate(.02f);
            far.LogicUpdate(.02f);
            Assert.That(near.HasTarget, Is.False);
            Assert.That(far.InDetectRange && far.InHateRange, Is.True);
        }

        private BattleEntity Spawn(GameObject prefab, float detect, float patrol)
        {
            var go = Object.Instantiate(prefab, _origin, Quaternion.identity, _root.transform);
            var reference = go.GetComponent<EnemyConfigReference>();
            EnemyEntityFactory.AssembleEnemy(go, reference.Config, reference.AiConfig, detect, patrol);
            return go.GetComponent<BattleEntity>();
        }
    }
}
