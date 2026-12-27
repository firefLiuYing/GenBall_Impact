using GenBall.BattleSystem.Command;
using UnityEngine;
using Yueyn.Fsm;

namespace GenBall.BattleSystem.Framework.AI
{
    public class AIDecisionWanderState : EnemyDecisionStateBase
    {
        private Vector3 _destination;
        private float _remaining;
        protected virtual bool CanPatrol => Agent.PatrolRadius > 0f;

        protected internal override void OnEnter(Fsm<EnemyDecisionLayer> fsm)
        {
            base.OnEnter(fsm);
            _remaining = 0f;
        }

        protected internal override void OnFixedUpdate(Fsm<EnemyDecisionLayer> fsm, float fixedDeltaTime)
        {
            if (Detect.HasTarget && Detect.InDetectRange)
            {
                ChangeState<AIDecisionChaseState>();
                return;
            }

            if (!CanPatrol)
            {
                IssueCommand(new MoveCommand(Vector3.zero));
                return;
            }

            _remaining -= fixedDeltaTime;
            if (_remaining <= 0f)
            {
                // The home point never follows the enemy, even after a long chase.
                Vector2 offset = Random.insideUnitCircle * Agent.PatrolRadius;
                _destination = Agent.PatrolOrigin + new Vector3(offset.x, 0f, offset.y);
                _remaining = StateConfig.duration > 0 ? StateConfig.duration : 3f;
            }

            Vector3 delta = _destination - Agent.Position;
            delta.y = 0f;
            // Jump movement normalizes its input. A zero command stops an airborne
            // Orbis over its destination instead of repeatedly jumping past it.
            if (delta.sqrMagnitude <= 0.04f)
            {
                IssueCommand(new MoveCommand(Vector3.zero));
                return;
            }
            var direction = delta.normalized;
            IssueCommand(new MoveCommand(direction * StateConfig.moveSpeed));
            IssueCommand(new FaceDirectionCommand(direction));
        }
    }
}
