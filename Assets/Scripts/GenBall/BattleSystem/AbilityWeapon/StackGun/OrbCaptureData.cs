using GenBall.BattleSystem.Command;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Mover;
using GenBall.Enemy;
using UnityEngine;

namespace GenBall.BattleSystem.AbilityWeapon.StackGun
{
    // Keep the encounter's original entity and its health intact until release.
    public readonly struct OrbCaptureData
    {
        public readonly BattleEntity Entity;

        public OrbCaptureData(BattleEntity entity)
        {
            Entity = entity;
            var control = entity.Get<OrbisControl>();
            if (control != null)
            {
                if (!control.Take(OrbState.Stored)) throw new System.InvalidOperationException("Already captured");
            }
            else entity.Get<IAttack>()?.Cancel();
            entity.GetComponent<RigidbodyMover>()?.SetVelocity(Vector3.zero);
            entity.gameObject.SetActive(false);
        }

        public void Release()
        {
            if (Entity && Entity.Get<DamageReceiverComponent>()?.IsDead == false)
            {
                var control = Entity.Get<OrbisControl>();
                if (control != null)
                {
                    if (!control.Contained) return;
                    control.Release(control.State);
                }
                Entity.gameObject.SetActive(true);
            }
        }
    }
}
