using GenBall.Enemy.AI;

namespace GenBall.BattleSystem.Framework.AI
{
    public class AIDecisionIdleState : AIDecisionWanderState
    {
        protected override bool CanPatrol => base.CanPatrol && StateConfig?.idleBehavior != IdleBehavior.Stationary;
    }
}
