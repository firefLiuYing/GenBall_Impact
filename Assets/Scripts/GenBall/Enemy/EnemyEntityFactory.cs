using GenBall.BattleSystem;
using GenBall.BattleSystem.Character;
using GenBall.BattleSystem.Command;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Mover;
using GenBall.BattleSystem.Navigation;
using GenBall.BattleSystem.Weapons.Accessory;
using GenBall.Enemy.AI;
using GenBall.Enemy.Attack;
using GenBall.Enemy.Detect;
using GenBall.BattleSystem.Executors;
using GenBall.Enemy.Visual;
using GenBall.Event;
using Yueyn.Event;
using UnityEngine;
using Yueyn.Main;

namespace GenBall.Enemy
{
    public static class EnemyEntityFactory
    {
        public static void AssembleEnemy(GameObject enemyInstance, EnemyConfigSo config, EnemyAIConfigSo aiConfig,
            float? detectRadius = null, float patrolRadius = 5f, System.Action<GameObject, int> onKill = null,
            OrbisKind kind = OrbisKind.Blue)
        {
            // 1. Get or add BattleEntity
            var entity = enemyInstance.GetComponent<BattleEntity>();
            if (entity == null)
                entity = enemyInstance.AddComponent<BattleEntity>();

            // 2. Find existing MB components on the GameObject
            var mover = enemyInstance.GetComponent<RigidbodyMover>();
            var groundDetect = enemyInstance.GetComponent<ICharacterGroundDetect>();

            // Freeze all rotation — sphere doesn't roll, facing handled by RigidbodyMover.SetRotation
            var rb = enemyInstance.GetComponent<Rigidbody>();
            if (rb != null)
                rb.constraints = RigidbodyConstraints.FreezeRotation;

            var attackTrigger = enemyInstance.GetComponentInChildren<AttackTrigger>();
            attackTrigger?.Init(enemyInstance);
            var barrier = enemyInstance.GetComponentInChildren<Barrier>();

            // Get or add DirectNavigator (as INavigator)
            var navigator = enemyInstance.GetComponent<DirectNavigator>();
            if (navigator == null)
                navigator = enemyInstance.AddComponent<DirectNavigator>();

            // 3. Create EnemyDetector with target layer and ranges from config
            float detection = detectRadius ?? config.detectRange;
            var detector = new EnemyDetector(
                enemyInstance.transform,
                LayerMask.GetMask("Player"),
                detection,
                Mathf.Max(detection, config.hateRange),
                OrbisAttack.Range(kind, config.attackRange));

            // Register detector early — EnemyDecisionLayer constructor reads it from entity
            entity.RegisterComponent(detector);

            // 4. Create StatComponent and set ALL initial stats from config
            var stats = new StatComponent(entity);
            stats.GetOrCreate("MaxHealth", config.maxHealth);
            stats.GetOrCreate("CurrentHealth", config.maxHealth);
            stats.GetOrCreate("Attack", config.attackDamage);
            stats.GetOrCreate("MoveSpeed", config.moveSpeed);
            entity.RegisterComponent(stats);

            // 5. Create EventDispatcherComponent — events from this point onward
            var eventDispatcher = new EventDispatcherComponent(entity);
            entity.RegisterComponent(eventDispatcher);
            eventDispatcher.Subscribe<HealthChangedEventData>((int)EntityEventId.HealthChanged, hit =>
            {
                if (hit.NewHealth < hit.OldHealth && hit.DamageSource &&
                    hit.DamageSource == SystemRepository.Instance.GetSystem<GenBall.Player.IPlayerSystem>()?.Player)
                    CEventRouter.Instance.FireNow((int)GlobalEventId.EnemyHit, hit.NewHealth <= 0, hit.IsPeriodic);
            });

            // 6. Create framework components
            var damageReceiver = new DamageReceiverComponent(entity);
            var buffContainer = new BuffContainerComponent();
            var attackComp = new AttackComponent(entity, new SimpleDamageCalculator());
            var dispatcher = new CommandDispatcherComponent();

            // 7. Create executors (all from config)
            var jumpMoveExecutor = new EnemyJumpMoveExecutor(mover, config, groundDetect, navigator);
            var gravityExecutor = new EnemyGravityExecutor(mover, config, dispatcher, groundDetect);
            var jumpExecutor = new EnemyJumpExecutor(mover, config.jumpForce);
            var faceExecutor = new EnemyFaceExecutor(enemyInstance.transform, 720f);

            var control = new OrbisControl(entity, kind, config.weightLevel);
            entity.RegisterComponent(control);
            IAttack attack = null;
            if (kind != OrbisKind.Blue)
                attack = new OrbisAttack(entity, kind, detector, config.attackSpacing);
            else if (barrier != null && attackTrigger != null)
                attack = new EnemyDashExecutor(mover, entity, config, detector, attackTrigger, barrier);

            // 8. Register executors on CommandDispatcher
            dispatcher.RegisterExecutor<MoveCommand>(jumpMoveExecutor);
            dispatcher.RegisterExecutor<JumpCommand>(jumpExecutor);
            dispatcher.RegisterExecutor<FaceDirectionCommand>(faceExecutor);
            if (attack != null) dispatcher.RegisterExecutor<AttackCommand>(attack);

            // 9. Register executors on entity BEFORE decision layer (it reads them)
            entity.RegisterComponent(jumpMoveExecutor);
            entity.RegisterComponent(gravityExecutor);
            entity.RegisterComponent(jumpExecutor);
            entity.RegisterComponent(faceExecutor);
            if (attack != null)
            {
                if (attack is EnemyDashExecutor dash) entity.RegisterComponent(dash);
                if (attack is OrbisAttack special) entity.RegisterComponent(special);
                entity.RegisterComponentAs<IAttack>(attack);
            }

            // 10. Create decision layer with AI config (now can find dashExecutor via entity.Get)
            var decisionLayer = new EnemyDecisionLayer(entity, aiConfig, patrolRadius);
            decisionLayer.Dispatcher = dispatcher;
            entity.RegisterComponent(decisionLayer);

            // 11. Create HitReactionComponent (following player pattern)
            var hitReaction = new HitReactionComponent(dispatcher, eventDispatcher, stunDuration: 0.3f);
            entity.RegisterComponent(hitReaction);

            // 12. Create DeathComponent with enemy-specific death handler
            var deathComponent = new DeathComponent(entity, new EnemyDeathHandler(config, onKill));
            entity.RegisterComponent(deathComponent);

            // 13. Register remaining components
            entity.RegisterComponent(damageReceiver);
            entity.RegisterComponent(new BurnEffect(entity));
            entity.RegisterComponentAs<IDamageable>(damageReceiver);
            entity.RegisterComponentAs<IHealth>(damageReceiver);
            entity.RegisterComponent(buffContainer);
            entity.RegisterComponent(attackComp);
            entity.RegisterComponent(dispatcher);
            var visualRoot = enemyInstance.GetComponent<EnemyConfigReference>()?.VisualRoot
                             ?? enemyInstance.transform.Find("Visual");
            if (visualRoot != null)
            {
                control.Paint(visualRoot);
                entity.RegisterComponent(new SquashStretchVisual(visualRoot, mover, groundDetect, config, entity));
            }
        }
    }

    /// <summary>
    /// Enemy-specific death behavior: logs death info and destroys the GameObject.
    /// </summary>
    internal class EnemyDeathHandler : IDeathHandler
    {
        private readonly EnemyConfigSo _config;

        private readonly System.Action<GameObject, int> _onKill;

        public EnemyDeathHandler(EnemyConfigSo config, System.Action<GameObject, int> onKill = null)
        {
            _config = config;
            _onKill = onKill;
        }

        public void OnDeath(BattleSystem.DeathInfo deathInfo)
        {
            Debug.Log($"[Enemy] {deathInfo.Victim.name} died, killPoints={_config.killPoints}");

            var player = SystemRepository.Instance.GetSystem<GenBall.Player.IPlayerSystem>()?.Player;
            bool credited = player && deathInfo.Killer == player;
            if (credited) player.GetComponent<BattleEntity>()?.Get<WeaponLoadout>()?.OnKill();
            // Encounter membership ends even for deaths without player credit.
            if (_onKill != null)
                _onKill(deathInfo.Victim, credited ? _config.killPoints : 0);
            else if (credited)
                SystemRepository.Instance.GetSystem<IEvolutionSystem>()?.AddKillPoints(_config.killPoints);

            // TODO Phase E: integrate with CPoolManager for proper recycle
            deathInfo.Victim.SetActive(false);
            Object.Destroy(deathInfo.Victim);
        }
    }
}
