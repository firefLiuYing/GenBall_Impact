using GenBall.BattleSystem.AbilityWeapon;
using GenBall.BattleSystem;
using GenBall.BattleSystem.Character;
using GenBall.BattleSystem.Command;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Mover;
using GenBall.BattleSystem.Weapons.Factory;
using GenBall.BattleSystem.Weapons;
using GenBall.BattleSystem.Weapons.Accessory;
using GenBall.CombatState;
using GenBall.Event;
using GenBall.GameCamera;
using GenBall.Interact;
using GenBall.BattleSystem.Executors;
using GenBall.Player;
using GenBall.Player.Input;
using UnityEngine;
using Yueyn.Event;
using Yueyn.Main;

namespace GenBall.BattleSystem.EntityAssembly
{
    public static class PlayerEntityFactory
    {
        public static void AssemblePlayer(GameObject playerInstance, PlayerConfig config)
        {
            // 1. Get or add BattleEntity component
            var entity = playerInstance.GetComponent<BattleEntity>();
            if (entity == null)
                entity = playerInstance.AddComponent<BattleEntity>();

            // 2. Find MonoBehaviours on playerInstance
            var mover = playerInstance.GetComponent<RigidbodyMover>();
            var playerMoveExecutor = new PlayerMoveExecutor();
            playerMoveExecutor.Init(mover, config.speed);
            var inputHandler = playerInstance.GetComponentInChildren<InputHandler>();
            var groundDetect = playerInstance.GetComponent<ICharacterGroundDetect>()
                               ?? playerInstance.GetComponentInChildren<ICharacterGroundDetect>();

            // WeaponAttackExecutor (pure C#) replaces WeaponExecutor MB.
            // Read weaponSpawnPoint from the old WeaponExecutor's serialized field
            // (carefully positioned on the prefab, cannot be found by path reliably).
            var oldWeaponExecutor = playerInstance.GetComponentInChildren<WeaponExecutor>();
            var weaponSpawnPoint = oldWeaponExecutor != null
                ? oldWeaponExecutor.WeaponSpawnPoint
                : playerInstance.transform;
            var weaponAttackExecutor = new WeaponAttackExecutor(entity, weaponSpawnPoint);

            // Create weapon visibility executor for ability weapon transitions
            var visibilityExecutor = new WeaponVisibilityExecutor(null);

            var rotater = playerInstance.GetComponent<PlayerRotateExecutor>();
            rotater.Init(config.horizontalSensitivity, config.verticalSensitivity);
            // MainCameraTransform/FirstPersonCamera is a structural guarantee on the prefab.
            var mainCameraArm = playerInstance.transform.Find("MainCameraTransform");
            var firstPersonCamera = mainCameraArm != null ? mainCameraArm.GetComponentInChildren<Camera>() : null;

            // 3. Create StatComponent and set ALL initial stats
            var stats = new StatComponent(entity);
            stats.GetOrCreate("MaxHealth", 100f);
            stats.GetOrCreate("CurrentHealth", 100f);
            stats.GetOrCreate("Attack", 10f);
            stats.GetOrCreate("MoveSpeed", 5f);
            stats.GetOrCreate("MaxShield", 100f);
            stats.GetOrCreate("Shield", 100f);
            entity.RegisterComponent(stats);
            var loadout = new WeaponLoadout(stats);
            entity.RegisterComponent(loadout);

            // 4. Create EventDispatcherComponent
            var eventDispatcher = new EventDispatcherComponent(entity);
            entity.RegisterComponent(eventDispatcher);

            // 5. Create framework components
            var damageReceiver = new DamageReceiverComponent(entity);
            var buffContainer = new BuffContainerComponent();
            var attackComp = new AttackComponent(entity, new WeaponDamageCalculator());
            var dispatcher = new CommandDispatcherComponent();

            // 6. Create executors
            // Jump executor — provides extra force beyond gravity during jump
            var jumpExecutor = new PlayerJumpExecutor(mover, config, groundDetect);
            // Dash executor — cancels jump on activation; registered LAST to overwrite all other velocity
            var dashExecutor = new PlayerDashExecutor(mover, config, entity, jumpExecutor);

            // Gravity executor — checks dispatcher for BlocksGravity (e.g., dash)
            var gravityExecutor = new PlayerGravityExecutor(mover, groundDetect, config, dispatcher);

            // Interact executor — sight detection is handled by InteractSystem (IFrameUpdate)
            var interactSystem = SystemRepository.Instance.GetSystem<IInteractSystem>();
            interactSystem.Configure(config.coneHalfAngle, config.maxInteractDistance, config.interactableLayer);
            var interactExecutor = new PlayerInteractExecutor(interactSystem);

            // 7. Register executors on dispatcher
            dispatcher.RegisterExecutor<MoveCommand>(playerMoveExecutor);
            dispatcher.RegisterExecutor<JumpCommand>(jumpExecutor);
            dispatcher.RegisterExecutor<DashCommand>(dashExecutor);
            dispatcher.RegisterExecutor<AttackCommand>(weaponAttackExecutor);
            dispatcher.RegisterExecutor<ReloadCommand>(weaponAttackExecutor);
            dispatcher.RegisterExecutor<SwitchWeaponCommand>(weaponAttackExecutor);
            dispatcher.RegisterExecutor<InteractCommand>(interactExecutor);
            if (rotater != null)
                dispatcher.RegisterExecutor<RotateCommand>(rotater);
            dispatcher.RegisterExecutor<WeaponVisibilityCommand>(visibilityExecutor);

            var wheelExecutor = new WheelExecutor();
            dispatcher.RegisterExecutor<WheelCommand>(wheelExecutor);

            // 8. Create input adapter and decision layer (event-driven)
            var inputAdapter = new PlayerInputAdapter(inputHandler);
            var decisionLayer = new PlayerDecisionLayer(entity, inputAdapter, config);
            decisionLayer.Dispatcher = dispatcher;

            // 9. Create DeathComponent
            var deathComponent = new DeathComponent(entity, new PlayerDeathHandler());

            // 9.5. Create HitReactionComponent
            var hitReaction = new HitReactionComponent(dispatcher, eventDispatcher, stunDuration: 0.3f);

            // 10. Register everything on BattleEntity.
            // Order no longer matters for velocity correctness — blocking is declarative
            // (IArbitratedCommand.BlocksMove/BlocksRotate/BlocksGravity).
            entity.RegisterComponent(damageReceiver);
            entity.RegisterComponentAs<IDamageable>(damageReceiver);
            entity.RegisterComponentAs<IHealth>(damageReceiver);
            entity.RegisterComponent(buffContainer);
            entity.RegisterComponent(attackComp);
            entity.RegisterComponent(dispatcher);
            entity.RegisterComponent(gravityExecutor);
            entity.RegisterComponent(jumpExecutor);
            entity.RegisterComponent(dashExecutor);
            entity.RegisterComponent(decisionLayer);
            entity.RegisterComponent(deathComponent);
            entity.RegisterComponent(hitReaction);
            entity.RegisterComponent(weaponAttackExecutor);
            entity.RegisterComponent(visibilityExecutor);
            entity.RegisterComponent(new GenBall.Enemy.PlayerRestraint(entity));
            entity.RegisterComponent(wheelExecutor);
            entity.RegisterComponentAs<IWheel>(wheelExecutor);

            // 11. Register player camera with ICameraSystem
            var cameraSystem = SystemRepository.Instance.GetSystem<ICameraSystem>();
            if (cameraSystem != null && firstPersonCamera != null)
            {
                cameraSystem.RegisterPlayerCamera(firstPersonCamera.transform);
            }

            // 12. Bridge entity-local health events to global CEventRouter for HUD
            eventDispatcher.Subscribe<HealthChangedEventData>((int)EntityEventId.HealthChanged,
                data =>
                {
                    CEventRouter.Instance.FireNow((int)GlobalEventId.HealthChanged, (int)data.NewHealth);
                    CEventRouter.Instance.FireNow((int)GlobalEventId.MaxHealthChanged, (int)data.MaxHealth);
                });

            eventDispatcher.Subscribe<StatChangedEventData>((int)EntityEventId.StatChanged,
                data =>
                {
                    if (data.StatName == "Shield" || data.StatName == "MaxShield") loadout.RefreshShield();
                    if (data.StatName == "MaxShield")
                        CEventRouter.Instance.FireNow((int)GlobalEventId.MaxArmorChanged, (int)data.NewValue);
                    if (data.StatName == "Shield")
                        CEventRouter.Instance.FireNow((int)GlobalEventId.ArmorChanged, (int)data.NewValue);
                });

            // Fire initial values so HUD shows correct state immediately
            CEventRouter.Instance.FireNow((int)GlobalEventId.HealthChanged, (int)stats.GetValue("CurrentHealth"));
            CEventRouter.Instance.FireNow((int)GlobalEventId.MaxHealthChanged, (int)stats.GetValue("MaxHealth"));
            CEventRouter.Instance.FireNow((int)GlobalEventId.ArmorChanged, (int)stats.GetValue("Shield"));
            CEventRouter.Instance.FireNow((int)GlobalEventId.MaxArmorChanged, (int)stats.GetValue("MaxShield"));

            var evolution = SystemRepository.Instance.GetSystem<IEvolutionSystem>();
            var weaponId = evolution?.CurrentStage?.weaponId ?? WeaponId.Pistol;
            var defaultWeapon = WeaponEntityFactory.Create(weaponId, weaponSpawnPoint);
            if (defaultWeapon != null)
            {
                weaponAttackExecutor.EquipWeapon(defaultWeapon);
            }
            else
            {
                Debug.LogWarning("[PlayerEntityFactory] 默认手枪创建失败，" +
                    "请确认手枪 prefab 已挂载 WeaponAssembly 组件且预制体路径正确。");
            }

            // Bind combat state and ability weapon systems to player
            SystemRepository.Instance.GetSystem<ICombatStateSystem>()?.BindPlayer(entity);
            var abilitySys = SystemRepository.Instance.GetSystem<IAbilityWeaponSystem>();
            entity.Get<PlayerDecisionLayer>().Abilities = abilitySys;
            abilitySys?.BindPlayer(entity, weaponAttackExecutor, visibilityExecutor);
        }
    }

    /// <summary>
    /// Placeholder: player-specific death behavior (respawn, game-over flow).
    /// </summary>
    internal class PlayerDeathHandler : IDeathHandler
    {
        public void OnDeath(DeathInfo deathInfo)
        {
            Debug.Log($"[PlayerDeath] Player died. Killer: {deathInfo.Killer}");
            deathInfo.Victim.GetComponent<BattleEntity>()?.Get<GenBall.Enemy.PlayerRestraint>()?.Release();
        }
    }
}
