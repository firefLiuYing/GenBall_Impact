using GenBall.BattleSystem.Framework;
using UnityEngine;
using Yueyn.Main;

namespace GenBall.BattleSystem.AbilityWeapon.StackGun
{
    // The projection moves, while the captured enemy remains inactive at its
    // last valid position. A miss or wall hit returns it to the encounter.
    public sealed class OrbProjectile : MonoBehaviour
    {
        private OrbCaptureData _orb;
        private BattleEntity _owner;
        private Vector3 _direction;
        private StackGunConfig _config;
        private float _remaining;
        private bool _resolved;

        public static void Launch(OrbCaptureData orb, BattleEntity owner, Vector3 origin, Vector3 direction, StackGunConfig config)
        {
            if (!orb.Entity) return;
            var control = orb.Entity.Get<GenBall.Enemy.OrbisControl>();
            if (control != null && !control.Take(GenBall.Enemy.OrbState.Flying)) return;
            var visual = orb.Entity.transform.Find("Model");
            var go = visual ? Instantiate(visual.gameObject) : new GameObject();
            go.name = "OrbProjection";
            control?.Paint(go.transform);
            go.transform.position = origin;
            go.transform.localScale = Vector3.one * .7f;
            var projectile = go.AddComponent<OrbProjectile>();
            projectile._orb = orb;
            projectile._owner = owner;
            projectile._direction = direction.normalized;
            projectile._config = config;
            projectile._remaining = config.ProjectileLifetime;
        }

        private void FixedUpdate()
        {
            if (_resolved) return;
            if (!_owner || !_orb.Entity || (_remaining -= Time.fixedDeltaTime) <= 0)
            {
                Resolve(null);
                return;
            }

            float distance = _config.ProjectileSpeed * Time.fixedDeltaTime;
            BattleEntity target = null;
            Vector3 contact = default;
            bool blocked = false;
            foreach (var hit in Physics.SphereCastAll(transform.position, .35f, _direction, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var entity = hit.collider.GetComponentInParent<BattleEntity>();
                if (entity == _owner || hit.distance > distance) continue;
                blocked = true;
                distance = hit.distance;
                contact = hit.point;
                target = entity;
            }
            var start = transform.position;
            transform.position += _direction * distance;
            // Sweep only the unobstructed part of the step. A ring can intercept the
            // projection before impact, but never through a closer enemy or wall.
            var field = _owner.Get<IFieldReactions>();
            if (field != null && field.Intercept(start, transform.position))
            {
                Resolve(null);
                return;
            }
            if (!blocked) return;
            if (!target && _orb.Entity.Get<GenBall.Enemy.OrbisControl>()?.Kind == GenBall.Enemy.OrbisKind.Acid)
                field?.AcidLanded(contact, .05f);
            Resolve(target);
        }

        private void Resolve(BattleEntity target)
        {
            _resolved = true;
            _orb.Release();
            if (_orb.Entity && target && target.Has<EnemyDecisionLayer>() && target.Get<DamageReceiverComponent>()?.IsDead == false)
            {
                Damage(target);
                Damage(_orb.Entity);
            }
            Destroy(gameObject);
        }

        private void Damage(BattleEntity entity)
        {
            var info = DamageInfo.Create(entity.gameObject, _config.BaseDamage, new(), _direction,
                attacker: _owner.gameObject);
            SystemRepository.Instance.GetSystem<IDamageSystem>().ApplyDamage(info);
        }

        private void OnDestroy()
        {
            if (!_resolved && _owner && _owner.gameObject.scene.isLoaded) _orb.Release();
        }
    }
}
