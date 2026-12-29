using GenBall.Player;
using GenBall.BattleSystem.Command;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Mover;
using GenBall.Framework.Entity;
using UnityEngine;

namespace GenBall.BattleSystem.Executors
{
    /// <summary>
    /// Execute layer: handles dash.
    /// - Invincible phase (invincibleTime): player is invincible, moves at dash speed.
    /// - Ending phase (endingTime): player is vulnerable, stops moving (recovery).
    /// - Can be initiated in air — clears vertical velocity.
    /// - Cancels active jump on activation.
    /// All velocity reads/writes go through RigidbodyMover.
    /// </summary>
    public class PlayerDashExecutor : IDash, IEntityLogicUpdate
    {
        private readonly RigidbodyMover _mover;
        private readonly BattleEntity _entity;
        private readonly IJump _jumpExecutor;

        private readonly float _invincibleTime;
        private readonly float _endingTime;

        private float _dashSpeed;
        private float _dashStartTime;
        private Vector3 _dashDirection;

        public bool IsDashing { get; private set; }

        public PlayerDashExecutor(RigidbodyMover mover, PlayerConfig config, BattleEntity entity,
            IJump jumpExecutor)
        {
            _mover = mover;
            _entity = entity;
            _jumpExecutor = jumpExecutor;

            _invincibleTime = config.invincibleTime;
            _endingTime = config.endingTime;
            _dashSpeed = config.dashSpeed;
        }

        public void Dash(DashCommand cmd)
        {
            // The dispatcher sends a zero dash when a higher priority action interrupts.
            if (cmd.Speed <= 0 || cmd.Direction == Vector3.zero)
            {
                if (IsDashing) StopDash();
                return;
            }

            // Cancel active jump
            _jumpExecutor?.Cancel();

            IsDashing = true;
            _dashStartTime = Time.time;
            _dashDirection = cmd.Direction;
            _dashSpeed = cmd.Speed;

            // Set dash velocity (y = 0 — clear vertical for in-air dash)
            _mover.SetVelocity(_dashDirection.normalized * _dashSpeed);

            var damageReceiver = _entity.Get<DamageReceiverComponent>();
            if (damageReceiver != null)
                damageReceiver.IsInvincible = true;
        }

        public void LogicUpdate(float deltaTime)
        {
            if (!IsDashing)
                return;

            float elapsed = Time.time - _dashStartTime;

            if (elapsed < _invincibleTime)
            {
                // Invincible dash phase: maintain dash velocity
                var vel = _mover.Velocity;
                vel.x = _dashDirection.normalized.x * _dashSpeed;
                vel.z = _dashDirection.normalized.z * _dashSpeed;
                vel.y = 0f;
                _mover.SetVelocity(vel);
            }
            else
            {
                StopDash(recovering: elapsed < _invincibleTime + _endingTime);
            }
        }

        private void StopDash(bool recovering = false)
        {
            IsDashing = recovering;
            var receiver = _entity.Get<DamageReceiverComponent>();
            if (receiver != null) receiver.IsInvincible = false;
            _mover.SetVelocity(Vector3.zero);
        }
    }
}
