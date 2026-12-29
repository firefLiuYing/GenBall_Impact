using Yueyn.Main;
using GenBall.BattleSystem.Framework;

namespace GenBall.CombatState
{
    public interface ICombatStateSystem : ISystem
    {
        bool IsInCombat { get; }
        void SetEncounter(bool active);
        void BindPlayer(BattleEntity player);
    }
}
