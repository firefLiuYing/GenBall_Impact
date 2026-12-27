using System;
using System.Collections.Generic;
using UnityEngine;

namespace GenBall.BattleSystem.Weapons.Accessory
{
    public class EvolutionConfig : ScriptableObject
    {
        public List<EvolutionStageConfig> stageConfigs = new();
    }

    [Serializable]
    public class EvolutionStageConfig
    {
        public WeaponId weaponId;
        public string displayName;
        public int maxLoad;
        [Min(0), Tooltip("累计进化点，换枪后保留")]
        public int needKillPoints;
    }
}
