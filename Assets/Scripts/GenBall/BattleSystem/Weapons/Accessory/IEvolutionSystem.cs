using Yueyn.Main;

namespace GenBall.BattleSystem.Weapons.Accessory
{
    public interface IEvolutionSystem : ISystem
    {
        EvolutionConfig Config { get; }
        WeaponId SecondWeapon { get; set; }
        int MaxEvolutionLevel { get; }
        int CurrentEvolutionLevel { get; set; }
        int KillPoints { get; }
        void ResetProgress();
        bool CanEvolve { get; }
        EvolutionStageConfig Stage(int level);
        EvolutionStageConfig CurrentStage { get; }
        EvolutionStageConfig NextStage { get; }
        EquipInfo GetEquipInfo(int level);

        /// <summary>Add kill points (called when an enemy is killed). Fires update events.</summary>
        void AddKillPoints(int points);
    }
}
