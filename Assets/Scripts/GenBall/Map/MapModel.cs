using System;
using GenBall.Event.Params;
using System.Collections.Generic;
using UnityEngine;

namespace GenBall.Map
{
    /// <summary>
    /// 储存已解锁的场景
    /// </summary>
    [Serializable]
    public class MapModel:ScriptableObject
    {
        public List<SceneModel>  scenes = new List<SceneModel>();
    }
    /// <summary>
    /// 储存持久化场景数据
    /// </summary>
    [Serializable]
    public class SceneModel
    {
        public string sceneName;
        public string displayName;
        public List<SavePointModel> savePoints = new();
        public List<EnemyUnitModel> enemyUnits = new();
    }

    /// <summary>
    /// 存档点信息
    /// </summary>
    [Serializable]
    public class SavePointModel
    {
        public int id;
        public string displayName;
        public Vector3 spawnPosition;
        public Quaternion spawnRotation;
    }

    /// <summary>
    /// 地图敌人个体信息
    /// </summary>
    [Serializable]
    public class EnemyUnitModel
    {
        public int id;
        public string enemyType;
        public Vector3 spawnPosition;
        public Quaternion spawnRotation;
        public float patrolRadius = 5f;
        public float detectRadius = 10f;
        public int aiBehavior;

        public SpawnEnemyParams ToSpawnParams() => new SpawnEnemyParams
        {
            enemyType = enemyType,
            spawnPosition = spawnPosition,
            spawnRotation = spawnRotation,
            patrolRadius = patrolRadius,
            detectRadius = detectRadius,
            aiBehavior = aiBehavior,
        };
    }
}