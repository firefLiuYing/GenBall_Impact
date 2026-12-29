using GenBall.BattleSystem.Command;
using GenBall.BattleSystem.Executors;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Mover;
using GenBall.Framework.Entity;
using UnityEngine;

namespace GenBall.Enemy
{
    // Kept separate from menu locks. Ending a bite must never unpause a menu.
    public sealed class PlayerRestraint : IEntityLogicUpdate
    {
        private readonly BattleEntity _player;
        private readonly RigidbodyMover _mover;
        private BattleEntity _captor;
        private Vector3 _outward;
        private float _ejection;
        public bool Held => _captor;
        public bool Forced => Held || _ejection > 0;
        public PlayerRestraint(BattleEntity player)
        {
            _player = player;
            _mover = player.GetComponent<RigidbodyMover>();
        }

        public bool Hold(BattleEntity captor)
        {
            var health = _player.Get<DamageReceiverComponent>();
            if (Forced || !_player.isActiveAndEnabled || health.IsDead || health.IsInvincible) return false;
            _captor = captor;
            _outward = Vector3.ProjectOnPlane(_player.transform.position - captor.transform.position, Vector3.up).normalized;
            if (_outward == Vector3.zero) _outward = Vector3.back;
            var dispatcher = _player.Get<CommandDispatcherComponent>();
            dispatcher.ClearBuffer();
            dispatcher.Issue(new StunCommand(.1f));
            _player.Get<PlayerJumpExecutor>()?.Cancel();
            _player.Get<WeaponAttackExecutor>()?.Cancel();
            _player.Get<PlayerDecisionLayer>().Abilities?.DeactivateWeapon();
            _mover.SetVelocity(Vector3.zero);
            return true;
        }

        public void Release(bool eject = false)
        {
            if (!Forced) return;
            _captor = null;
            _ejection = eject ? .28f : 0;
            if (_mover) _mover.SetVelocity(eject ? _outward * 9 + Vector3.up * 3 : Vector3.zero);
        }

        public void LogicUpdate(float dt)
        {
            if (Held)
            {
                var delta = _captor.transform.position - _player.transform.position;
                _mover.SetVelocity(Vector3.ClampMagnitude(Vector3.ProjectOnPlane(delta, Vector3.up) * 5, 6));
            }
            else if (_ejection > 0)
            {
                _ejection -= dt;
                if (_ejection <= 0) _mover.SetVelocity(Vector3.up * _mover.Velocity.y);
            }
        }
    }
}
