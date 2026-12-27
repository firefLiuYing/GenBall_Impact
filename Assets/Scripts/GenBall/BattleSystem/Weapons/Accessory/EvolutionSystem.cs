using System.Collections.Generic;
using GenBall.Event;
using GenBall.Event.Generated;
using Yueyn.Event;
using Yueyn.Resource;

namespace GenBall.BattleSystem.Weapons.Accessory
{
    public class EvolutionSystem : IEvolutionSystem
    {
        private EvolutionConfig _config;
        private int _level;

        public int MaxEvolutionLevel => _config?.stageConfigs?.Count ?? 0;
        public int KillPoints { get; private set; }
        public EvolutionStageConfig CurrentStage => Stage(_level);
        public EvolutionStageConfig NextStage => Stage(_level + 1);
        public bool CanEvolve => NextStage != null && KillPoints >= NextStage.needKillPoints;

        // Levels are one-based in the HUD and the loadout API.
        public int CurrentEvolutionLevel
        {
            get => _level;
            set
            {
                if (Stage(value) == null || _level == value) return;
                _level = value;
                CEventRouter.Instance.Fire(GlobalEventIds.Weapon_Level, value);
                CEventRouter.Instance.FireNow((int)GlobalEventId.LevelChanged, value);
            }
        }

        private EvolutionStageConfig Stage(int level) =>
            level >= 1 && level <= MaxEvolutionLevel ? _config.stageConfigs[level - 1] : null;

        public EquipInfo GetEquipInfo(int level) =>
            new EquipInfo { WeaponId = Stage(level)?.weaponId ?? WeaponId.Pistol };

        private const string ConfigPath = "Assets/AssetBundles/Config/EvolutionConfig.asset";

        public void Init()
        {
            _config = CResourceManager.Instance.LoadSync<EvolutionConfig>(ConfigPath);
            ResetProgress();
        }

        public void ResetProgress()
        {
            KillPoints = 0;
            _level = 1;
            CEventRouter.Instance.Fire(GlobalEventIds.Player_KillPoints, 0);
            CEventRouter.Instance.Fire(GlobalEventIds.Weapon_Level, _level);
            CEventRouter.Instance.FireNow((int)GlobalEventId.KillPointsChanged, 0);
            CEventRouter.Instance.FireNow((int)GlobalEventId.LevelChanged, _level);
        }

        public void AddKillPoints(int points)
        {
            if (points <= 0) return;
            KillPoints += points;
            CEventRouter.Instance.Fire(GlobalEventIds.Player_KillPoints, KillPoints);
            CEventRouter.Instance.FireNow((int)GlobalEventId.KillPointsChanged, KillPoints);
        }

        public void UnInit()
        {
            if (_config) CResourceManager.Instance.Unload(ConfigPath);
            _config = null;
        }
    }

    public class EquipInfo
    {
        public WeaponId WeaponId;
        public List<AccessoryId> Accessories = new();
    }
}
