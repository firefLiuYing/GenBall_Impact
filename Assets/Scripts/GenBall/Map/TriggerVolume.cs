using System.Collections.Generic;
using GenBall.Event;
using GenBall.Event.Params;
using UnityEngine;

namespace GenBall.Map
{
    /// <summary>
    /// A trigger zone that fires a designer-selected event when an object
    /// on the target layers enters it. Uses OnTriggerEnter via a child
    /// TriggerObject at runtime.
    ///
    /// EventAdapter is embedded as a serialized field — the same pattern
    /// can be used by doors, buttons, pressure plates, and other mechanisms.
    /// </summary>
    [PlaceableCategory("SceneTrigger", "触发区域", 20)]
    public class TriggerVolume : MonoBehaviour, IScenePlaceable
    {
        [SerializeField]
        private string triggerName = "New Trigger Volume";

        [SerializeField]
        private EventAdapter onEnter = new();

        [SerializeField]
        private float radius = 2f;

        [SerializeField]
        private LayerMask targetLayers = -1;

        [SerializeField]
        private TriggerBehavior triggerBehavior = TriggerBehavior.Once;

        [SerializeField]
        [Tooltip("Max fire count, only relevant when Behavior = Limited.")]
        private int maxFireCount = 1;

        [SerializeField]
        [Tooltip("Minimum seconds between fires. 0 = no cooldown.")]
        private float cooldownSeconds;

        [SerializeField]
        [Tooltip("Optional spawn point for SpawnEnemy events. World position/rotation resolved at bake time.")]
        private Transform spawnPoint;

        [SerializeField, HideInInspector]
        private int id = -1;

        private void Reset() => targetLayers = LayerMask.GetMask("Player");

        // ── Public accessors ──

        public string TriggerName
        {
            get => triggerName;
            set => triggerName = value;
        }

        public EventAdapter OnEnter => onEnter;

        public float Radius
        {
            get => radius;
            set => radius = value;
        }

        public TriggerBehavior Behavior
        {
            get => triggerBehavior;
            set => triggerBehavior = value;
        }

        public LayerMask TargetLayers
        {
            get => targetLayers;
            set => targetLayers = value;
        }

        public Transform SpawnPoint
        {
            get => spawnPoint;
            set => spawnPoint = value;
        }

        // ── IScenePlaceable ──

        public int Id { get => id; set => id = value; }
        public string DisplayLabel => $"[{id}] {triggerName}";
        public string Category => "SceneTrigger";
        public Transform Anchor => transform;
        public bool IsDynamic => true;

        public object BakeToConfigData()
        {
            var serializedEvents = new List<SerializedTriggerEvent>();
            foreach (var entry in onEnter.Entries)
            {
                var paramTypeName = entry.parameters != null
                    ? entry.parameters.GetType().AssemblyQualifiedName
                    : null;
                var serializedParams = entry.parameters != null
                    ? JsonUtility.ToJson(entry.parameters)
                    : null;

                // The designer's manual coordinates must survive removing the override later.
                if (spawnPoint && entry.parameters is SpawnEnemyParams)
                {
                    var copy = JsonUtility.FromJson<SpawnEnemyParams>(serializedParams);
                    copy.spawnPosition = spawnPoint.position;
                    copy.spawnRotation = spawnPoint.rotation;
                    serializedParams = JsonUtility.ToJson(copy);
                }

                serializedEvents.Add(new SerializedTriggerEvent
                {
                    eventId = entry.eventId,
                    paramTypeName = paramTypeName,
                    serializedParams = serializedParams,
                });
            }

            return new SceneTriggerData
            {
                id = id,
                triggerName = triggerName,
                events = serializedEvents,
                position = transform.position,
                radius = radius,
                layerMask = targetLayers.value,
                activationType = TriggerActivationType.OnEnter,
                triggerMode = (int)TriggerMode.Collision,
                triggerBehavior = (int)triggerBehavior,
                maxFireCount = maxFireCount,
                cooldownSeconds = cooldownSeconds,
            };
        }

        public string Validate()
        {
            if (!(radius > 0f) || float.IsInfinity(radius))
                return "请将触发半径设为大于 0 的有限数值。";
            if (targetLayers.value == 0)
                return "没有任何层可以触发。请在目标层中勾选玩家等对象所在的层。";
            if (triggerBehavior == TriggerBehavior.Limited && maxFireCount < 1)
                return "限次模式至少需要 1 次触发机会。";
            if (triggerBehavior != TriggerBehavior.Once && (!(cooldownSeconds >= 0f) || float.IsInfinity(cooldownSeconds)))
                return "冷却时间需为非负数，填 0 可取消冷却。";
            var entries = onEnter?.Entries;
            if (entries == null || entries.Count == 0)
                return "请添加至少一个进入事件，例如 6001 刷怪。";
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || entry.eventId == 0)
                    return $"第 {i + 1} 条事件尚未选择。请选择事件或删除空行。";
                if (System.Enum.IsDefined(typeof(GlobalEventId), entry.eventId)) continue;
                if (entry.eventId != SceneEventOrchestrator.SpawnEnemyId)
                    return $"第 {i + 1} 条事件 [{entry.eventId}] 没有场景处理器。请改用 6001 刷怪或删除此行。";
                if (entry.parameters is not SpawnEnemyParams spawn)
                    return $"第 {i + 1} 条刷怪事件缺少正确参数。请重新选择 6001 刷怪。";
                var error = spawn.Validate();
                if (!string.IsNullOrEmpty(error)) return $"第 {i + 1} 条刷怪事件：{error}";
            }
            return null;
        }
    }
}
