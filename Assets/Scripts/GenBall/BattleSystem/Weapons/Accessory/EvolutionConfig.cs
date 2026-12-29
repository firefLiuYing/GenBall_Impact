using System;
using System.Collections.Generic;
using UnityEngine;

namespace GenBall.BattleSystem.Weapons.Accessory
{
    public class EvolutionConfig : ScriptableObject
    {
        public List<EvolutionStageConfig> stageConfigs = new();
        public EvolutionStageConfig shotgun;

        // A preset changes the second stage only. Never modify the shared asset at runtime.
        public EvolutionStageConfig Resolve(int level, WeaponId second)
        {
            if (level < 1 || stageConfigs == null || level > stageConfigs.Count) return null;
            if (level != 2) return stageConfigs[level - 1];
            return second switch
            {
                WeaponId.Rifle => stageConfigs[1],
                WeaponId.Shotgun => shotgun,
                _ => null
            };
        }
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
