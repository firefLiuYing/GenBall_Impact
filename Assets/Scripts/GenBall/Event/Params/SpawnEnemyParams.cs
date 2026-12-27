using GenBall.Map;
using UnityEngine;
using Yueyn.Event;

namespace GenBall.Event.Params
{
    [System.Serializable]
    [EventParamHint(6001)]
    public class SpawnEnemyParams : EventParameterBase
    {
        public string enemyType = "NormalOrbis";

        /// <summary>World position to spawn at. Populated at bake time from TriggerVolume.spawnPoint.</summary>
        public Vector3 spawnPosition;

        /// <summary>World rotation to spawn with. Populated at bake time from TriggerVolume.spawnPoint.</summary>
        public Quaternion spawnRotation = Quaternion.identity;

        [Tooltip("未发现目标时，相对出生点的巡逻半径（米）。填 0 原地待机。")]
        public float patrolRadius = 5f;
        [Tooltip("从敌人当前位置发现玩家的距离（米），必须大于 0。")]
        public float detectRadius = 10f;
        [Tooltip("目前仅支持 0（近战）。")]
        public int aiBehavior;

        public string Validate() => Validate(enemyType, patrolRadius, detectRadius, aiBehavior);

        public static string Validate(string type, float patrol, float detect, int behavior)
        {
            if (string.IsNullOrWhiteSpace(type) || !EnemyPrefabRegistry.TryGetPath(type, out _))
                return $"敌人类型“{type}”尚未注册。请改用 NormalOrbis 或先在 EnemyPrefabRegistry 注册。";
            if (!float.IsFinite(patrol) || patrol < 0)
                return "巡逻半径必须为非负数，原地待机请填 0。";
            if (!float.IsFinite(detect) || detect <= 0)
                return "感知半径必须大于 0，例如 10 米。";
            if (behavior != 0)
                return $"暂不支持 AI 行为 {behavior}，请改用近战（0）。";
            return null;
        }

        public override void Dispatch(int eventId)
            => CEventRouter.Instance.FireNow(eventId, this);
    }
}
