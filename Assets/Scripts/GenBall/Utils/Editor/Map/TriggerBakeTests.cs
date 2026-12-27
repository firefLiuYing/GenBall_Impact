using System.Collections.Generic;
using GenBall.Event;
using GenBall.Event.Editor;
using GenBall.Event.Params;
using GenBall.Map;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GenBall.Utils.Editor.Map
{
    public class TriggerBakeTests
    {
        private TriggerVolume _trigger;

        [SetUp]
        public void Create()
        {
            _trigger = new GameObject("Test volume").AddComponent<TriggerVolume>();
            _trigger.OnEnter.EventId = SceneEventOrchestrator.SpawnEnemyId;
            _trigger.OnEnter.Parameters = new SpawnEnemyParams();
        }

        [TearDown]
        public void Cleanup() => Object.DestroyImmediate(_trigger.gameObject);

        [TestCase(0)]
        [TestCase(6002)]
        [TestCase(6005)]
        [TestCase(7800)]
        public void UnhandledSceneEventIsRejected(int id)
        {
            _trigger.OnEnter.EventId = id;
            Assert.IsNotNull(_trigger.Validate());
        }

        [Test]
        public void RequireMatchingSpawnParametersAndNonEmptyLayer()
        {
            Assert.IsNull(_trigger.Validate());
            _trigger.OnEnter.Parameters = null;
            Assert.IsNotNull(_trigger.Validate());
            _trigger.OnEnter.Parameters = new OpenDoorParams();
            Assert.IsNotNull(_trigger.Validate());
            _trigger.OnEnter.Parameters = new SpawnEnemyParams { enemyType = "Unknown" };
            Assert.IsNotNull(_trigger.Validate());
            _trigger.OnEnter.Parameters = new SpawnEnemyParams();
            _trigger.TargetLayers = 0;
            Assert.IsNotNull(_trigger.Validate());
        }

        [Test]
        public void GlobalEventsUseTheirOwnRoute()
        {
            _trigger.OnEnter.EventId = (int)GlobalEventId.SceneReady;
            _trigger.OnEnter.Parameters = null;
            Assert.IsNull(_trigger.Validate());
        }

        [Test]
        public void BakeUsesSpawnPointWithoutChangingManualValues()
        {
            var spawn = (SpawnEnemyParams)_trigger.OnEnter.Parameters;
            spawn.spawnPosition = Vector3.right;
            var anchor = new GameObject("Spawn").transform;
            anchor.SetParent(_trigger.transform);
            anchor.position = Vector3.up * 4;
            anchor.rotation = Quaternion.Euler(0, 90, 0);
            _trigger.SpawnPoint = anchor;
            var data = (SceneTriggerData)_trigger.BakeToConfigData();
            var baked = JsonUtility.FromJson<SpawnEnemyParams>(data.events[0].serializedParams);
            Assert.AreEqual(anchor.position, baked.spawnPosition);
            Assert.Less(Quaternion.Angle(anchor.rotation, baked.spawnRotation), .1f);
            Assert.AreEqual(Vector3.right, spawn.spawnPosition);
            Assert.AreEqual(Quaternion.identity, spawn.spawnRotation);
        }

        [Test]
        public void AppendingAndSwitchingEventsDoesNotReuseEarlierParameters()
        {
            using var so = new SerializedObject(_trigger);
            var entries = so.FindProperty("onEnter._entries");
            EventAdapterDrawer.AddEmptyEntry(entries);
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreEqual(0, _trigger.OnEnter.Entries[1].eventId);
            Assert.IsNull(_trigger.OnEnter.Entries[1].parameters);
            var row = entries.GetArrayElementAtIndex(1);
            var id = row.FindPropertyRelative("eventId");
            var parameters = row.FindPropertyRelative("parameters");
            EventAdapterDrawer.SelectEvent(id, parameters, SceneEventOrchestrator.SpawnEnemyId);
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsInstanceOf<SpawnEnemyParams>(_trigger.OnEnter.Entries[1].parameters);
            Assert.AreNotSame(_trigger.OnEnter.Parameters, _trigger.OnEnter.Entries[1].parameters);
            Assert.IsNull(_trigger.Validate());
            EventAdapterDrawer.SelectEvent(id, parameters, (int)GlobalEventId.SceneReady);
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsNull(_trigger.OnEnter.Entries[1].parameters);
            Assert.IsInstanceOf<SpawnEnemyParams>(_trigger.OnEnter.Parameters);
        }

        [Test]
        public void DuplicateAndGlobalIdsCannotReplaceTheEventTable()
        {
            var entries = new[] { new PlacedEventEntry { id = 6001 }, new PlacedEventEntry { id = 6002 } };
            Assert.IsNull(PlacedEventTable.ValidateIds(entries));
            entries[1].id = 6001;
            Assert.IsNotNull(PlacedEventTable.ValidateIds(entries));
            entries[1].id = (int)GlobalEventId.SceneReady;
            Assert.IsNotNull(PlacedEventTable.ValidateIds(entries));
        }

        [Test]
        public void DuplicateIdsPinpointTheCopyWithoutReassigningIt()
        {
            _trigger.Id = 42;
            var copy = Object.Instantiate(_trigger, _trigger.transform);
            var targets = new List<Object>();
            Assert.IsFalse(BakingPipeline.RunValidation(new List<IScenePlaceable> { _trigger, copy },
                out var errors, targets));
            Assert.AreEqual(errors.Count, targets.Count);
            Assert.IsTrue(errors.Exists(e => e.Contains("42") && e.Contains("重复")));
            CollectionAssert.Contains(targets, copy);
            Assert.AreEqual(42, copy.Id);
        }
    }
}
