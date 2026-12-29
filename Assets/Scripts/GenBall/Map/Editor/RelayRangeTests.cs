using System.Linq;
using GenBall.Enemy;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GenBall.Map.Editor
{
    public sealed class RelayRangeTests
    {
        [Test]
        public void ShippedRange_HasTwoBakedAnchorsAndOnlyEncounterSpawns()
        {
            const string path = "Assets/Scenes/RelayRange.unity";
            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path));
            var config = AssetDatabase.LoadAssetAtPath<SceneConfigCollection>(
                "Assets/Resources/Configs/SceneConfigCollection.asset");
            var entry = config.scenes.Single(s => s.sceneName == RelayRange.SceneName);
            Assert.IsEmpty(entry.enemySpawns);
            Assert.IsEmpty(entry.triggers);
            Assert.AreEqual(RelayRange.Entrance, entry.defaultSavePointId);
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            var alreadyLoaded = scene.isLoaded;
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var range = roots.SelectMany(r => r.GetComponentsInChildren<RelayRange>()).Single();
                var camera = roots.SelectMany(r => r.GetComponentsInChildren<Camera>()).Single();
                Assert.Zero(camera.cullingMask & LayerMask.GetMask("Player", "FirstPersonWeapon"));
                Assert.IsNull(range.ValidateLayout());
                Assert.IsTrue(range.track.Contains(range.b.front));
                Assert.IsTrue(range.track.Contains(range.b.rear));
                Assert.IsTrue(range.Shutter.SqrDistance(new Vector3(0, .06f, 41)) < OrbisAttack.AcidRadius * OrbisAttack.AcidRadius);
                Assert.AreEqual(new[] { 1, 2 }, range.a.waves);
                Assert.AreEqual(new[] { 5, 6 }, range.b.waves);
                Assert.AreEqual(OrbisKind.Blue, range.a.Kind(1, 1));
                Assert.AreEqual(OrbisKind.Bomber, range.b.Kind(0, 0));
                CollectionAssert.AreEquivalent(new[] { OrbisKind.Blue, OrbisKind.Blue, OrbisKind.Blue,
                    OrbisKind.Bomber, OrbisKind.Acid, OrbisKind.Devourer },
                    Enumerable.Range(0, 6).Select(slot => range.b.Kind(1, slot)));
                var anchors = roots.SelectMany(r => r.GetComponentsInChildren<SavePointConfig>()).ToArray();
                Assert.AreEqual(2, anchors.Length);
                Assert.AreEqual(2, entry.savePoints.Count);
                foreach (var anchor in anchors)
                    Assert.AreEqual(anchor.PlayerSpawnPoint.position,
                        entry.savePoints.Single(p => p.id == anchor.Index).position);
                var entrance = entry.savePoints.Single(p => p.id == RelayRange.Entrance);
                var station = entry.savePoints.Single(p => p.id == RelayRange.Station);
                Assert.IsFalse(range.a.zone.Contains(entrance.position));
                Assert.IsTrue(range.station.Contains(station.position));
                Assert.IsFalse(range.b.zone.Contains(station.position));
                Assert.IsTrue(EnemyPrefabRegistry.TryGetPath(range.enemyType, out var prefab));
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(prefab));

            }
            finally
            {
                if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        public void RouteLengthChangesOnlyApproachAndEntrance(int count)
        {
            var route = Object.Instantiate(RelayRoute.Sunrise);
            const string path = "Assets/Scenes/RelayRange.unity";
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool loaded = scene.isLoaded;
            if (!loaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            var range = Object.Instantiate(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RelayRange>()).Single());
            try
            {
                var end = range.lever;
                var station = range.station;
                route.approach = Enumerable.Range(0, count).Select(i =>
                    new RelayRoute.Encounter { id = "Room" + i, waves = new[] { 1, 2 } }).ToArray();
                Assert.IsNull(range.Configure(route));
                Assert.AreEqual(count, range.Approach.Length);
                Assert.AreEqual(count, range.Gates.Distinct().Count());
                Assert.AreEqual(range.gate, range.Gates.Last());
                Assert.AreEqual(station, range.station);
                Assert.AreEqual(end, range.lever);
                Assert.AreEqual(3 * count, route.KillLimit(count));
                Assert.AreEqual(range.a.zone.center + range.EntranceOffset, range.Approach[0].zone.center);
                for (int i = 0; i < count; i++)
                {
                    Assert.AreEqual(range.Approach[i].zone.max.z, range.Gates[i].transform.position.z);
                    if (i > 0) Assert.Greater(range.Approach[i].zone.min.z, range.Approach[i - 1].zone.max.z);
                }
            }
            finally
            {
                Object.DestroyImmediate(range.gameObject);
                if (!loaded) EditorSceneManager.CloseScene(scene, true);
                Object.DestroyImmediate(route);
            }
        }

        [Test]
        public void InvalidEncounterFailsBeforeGeneratingGeometry()
        {
            var route = Object.Instantiate(RelayRoute.Sunrise);
            try
            {
                route.approach[0].id = route.finale.id;
                Assert.IsNotNull(route.Validate());
                route.approach[0].id = "First";
                route.approach[0].roster = new[] { OrbisKind.Acid };
                Assert.IsNotNull(route.Validate());
                route.approach[0].roster = null;
                route.approach[0].waves = new[] { 0 };
                Assert.IsNotNull(route.Validate());
            }
            finally { Object.DestroyImmediate(route); }
        }

        [Test]
        public void InvalidRoomOrSlot_IsRejectedBeforeSpawning()
        {
            var root = new GameObject("Validation");
            try
            {
                var range = root.AddComponent<RelayRange>();
                var zone = new Bounds(Vector3.zero, new Vector3(18, 8, 28));
                range.casing = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scenes/Relay/Frame.mat");
                range.track = new Bounds(Vector3.up * 1.5f, new Vector3(5, 3, 8));
                range.shutterZ = 7;
                range.lever = new Vector3(0, 1, 12);
                range.gate = root;
                range.station = zone;
                range.a = new RelayRange.Room { id = "A", zone = zone, waves = new[] { 1 } };
                range.b = new RelayRange.Room { id = "B", zone = zone, waves = new[] { 1 } };
                Assert.IsNull(range.ValidateLayout());
                range.ringZ = 5;
                Assert.IsNotNull(range.ValidateLayout());
                range.ringZ = 0;
                range.shutterZ = 10;
                Assert.IsNotNull(range.ValidateLayout());
                range.shutterZ = 7;
                range.b.id = range.a.id;
                Assert.IsNotNull(range.ValidateLayout());
                range.b.id = "B";
                range.b.waves[0] = 0;
                Assert.IsNotNull(range.ValidateLayout());
                range.b.waves[0] = 1;
                range.b.roster = new[] { OrbisKind.Blue, OrbisKind.Acid };
                Assert.IsNotNull(range.ValidateLayout());
                range.b.roster = new[] { (OrbisKind)99 };
                Assert.IsNotNull(range.ValidateLayout());
                range.b.roster = null;
                range.b.front = Vector3.forward * 20;
                Assert.IsNotNull(range.ValidateLayout());
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(-5, 5, 0, true)]
        [TestCase(5, -5, 0, true)]
        [TestCase(-5, 0, RelayCircuit.Radius, true)]
        [TestCase(-5, 5, RelayCircuit.Radius + .01f, false)]
        [TestCase(-5, -1, 0, false)]
        [TestCase(0, 0, 0, false)]
        public void RingTestsOnlyTheActualFlightSegment(float start, float end, float offset, bool expected)
        {
            Assert.AreEqual(expected, RelayCircuit.Crosses(new Vector3(offset, 1, start),
                new Vector3(offset, 1, end), Vector3.up));
        }

        [Test]
        public void AngledShotChecksTheIntersectionRatherThanEitherEndpoint()
        {
            Assert.IsTrue(RelayCircuit.Crosses(new Vector3(-3, 1, -2), new Vector3(3, 1, 2), Vector3.up));
            Assert.IsFalse(RelayCircuit.Crosses(new Vector3(0, 6, -1), new Vector3(0, 1, 1), Vector3.up));
        }
    }
}
