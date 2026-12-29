using GenBall.BattleSystem.Bullets;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Weapons.Components;
using GenBall.BattleSystem.Weapons.Components.Ammo;
using GenBall.BattleSystem.Weapons.Components.Spread;
using GenBall.BattleSystem.Weapons.Components.Trigger;
using GenBall.Event;
using GenBall.Framework.Config;
using Yueyn.Main;
using UnityEngine;
using Yueyn.Event;
using Yueyn.Resource;

namespace GenBall.BattleSystem.Weapons.Factory
{
    /// <summary>
    /// Assembles a BattleEntity on a weapon GameObject by reading its WeaponAssembly component.
    /// Validate scene resources before creating a replacement weapon.
    /// </summary>
    public static class WeaponEntityFactory
    {
        public static string PrefabPath(WeaponId weaponId) => $"Assets/AssetBundles/Common/Weapon/{weaponId}.prefab";

        public static bool Usable(WeaponId id, GameObject prefab, BulletConfigCollection bullets)
        {
            if (!prefab || !prefab.TryGetComponent<WeaponAssembly>(out var gun) ||
                !gun.BulletSpawnPoint ||
                !bullets || bullets.Get(gun.BulletConfigId) == null ||
                gun.AmmoType != AmmoArchetype.Magazine || gun.MagazineCapacity < 1 ||
                gun.Damage <= 0 || gun.FireInterval <= 0 || gun.ReloadTime <= 0) return false;
            var meshes = prefab.GetComponentsInChildren<MeshFilter>(true);
            if (meshes.Length == 0) return false;
            foreach (var mesh in meshes)
                if (!mesh.sharedMesh) return false;
            if (id != WeaponId.Shotgun) return gun.Archetype != WeaponArchetype.Shotgun;
            return gun.Archetype == WeaponArchetype.Shotgun && gun.ShotgunPelletCount > 1 &&
                gun.ShotgunSpreadAngle > 0 && gun.ShotgunSpreadAngle < 180;
        }

        private static GameObject Load(WeaponId id)
        {
            var prefab = CResourceManager.Instance.LoadForScene<GameObject>(PrefabPath(id));
            var bullets = SystemRepository.Instance.GetSystem<IConfigProvider>()?.GetConfig<BulletConfigCollection>();
            return Usable(id, prefab, bullets) ? prefab : null;
        }

        public static bool Available(WeaponId id) => Load(id) != null;

        /// <summary>Load weapon prefab by WeaponId, instantiate it, and assemble.</summary>
        public static BattleEntity Create(WeaponId weaponId, Transform parent)
        {
            var prefab = Load(weaponId);
            if (!prefab)
            {
                Debug.LogError($"[WeaponEntityFactory] Failed to load prefab: {PrefabPath(weaponId)}");
                return null;
            }

            var go = Object.Instantiate(prefab, parent, false);
            go.name = $"Weapon_{weaponId}";
            return Assemble(go);
        }

        /// <summary>The default starting weapon.</summary>
        public static BattleEntity CreateDefault(Transform parent)
        {
            return Create(WeaponId.Pistol, parent);
        }

        /// <summary>
        /// Assemble a BattleEntity onto an already-instantiated weapon GameObject.
        /// Reads WeaponAssembly from the GO to determine component composition.
        /// </summary>
        public static BattleEntity Assemble(GameObject go)
        {
            var assembly = go.GetComponent<WeaponAssembly>();
            if (assembly == null)
            {
                Debug.LogError($"[WeaponEntityFactory] {go.name} has no WeaponAssembly component.");
                return null;
            }

            var entity = go.GetComponent<BattleEntity>();
            if (entity == null)
                entity = go.AddComponent<BattleEntity>();

            // ── StatComponent ──
            var stats = new StatComponent(entity);
            stats.GetOrCreate("Damage", assembly.Damage);
            stats.GetOrCreate("FireInterval", assembly.FireInterval);
            PopulateAmmoStats(stats, assembly);
            PopulateSpreadStats(stats, assembly);

            // Bullet stats — base values from WeaponAssembly, modifiable by buffs at fire time
            stats.GetOrCreate("BulletSpeed", assembly.BulletSpeed);
            stats.GetOrCreate("BulletRadius", assembly.BulletRadius);
            stats.GetOrCreate("BulletSpeedMultiplier", 1f);
            stats.GetOrCreate("ExtraPenetrations", 0f);
            stats.GetOrCreate("ExtraBounces", 0f);
            entity.RegisterComponent(stats);

            // ── BuffContainer (future accessory buffs) ──
            entity.RegisterComponent(new BuffContainerComponent());

            // ── EventDispatcher ──
            entity.RegisterComponent(new EventDispatcherComponent(entity));

            // ── Ammo ──
            switch (assembly.AmmoType)
            {
                case AmmoArchetype.Magazine:
                    var mag = new WeaponMagazineExecutor(entity);
                    entity.RegisterComponent(mag);
                    entity.RegisterComponentAs<IAmmoSystem>(mag);
                    break;
                case AmmoArchetype.Heat:
                    var heat = new HeatComponent(entity);
                    entity.RegisterComponent(heat);
                    entity.RegisterComponentAs<IAmmoSystem>(heat);
                    break;
                case AmmoArchetype.Infinite:
                    entity.RegisterComponent<IAmmoSystem>(new InfiniteAmmoComponent());
                    break;
            }

            // ── Trigger behavior ──
            ITriggerBehavior behavior = assembly.Archetype switch
            {
                WeaponArchetype.SemiAutoPistol => new SemiAutoTriggerBehavior(),
                WeaponArchetype.FullAutoRifle => new FullAutoTriggerBehavior(),
                WeaponArchetype.Shotgun => new ShotgunTriggerBehavior(
                    assembly.ShotgunPelletCount, assembly.ShotgunSpreadAngle),
                WeaponArchetype.ChargeLaser => new ChargeTriggerBehavior(
                    assembly.ChargeMaxTime, assembly.ChargeMaxDamageMult),
                _ => new SemiAutoTriggerBehavior()
            };

            // ── WeaponFireDecision ──
            entity.RegisterComponent<IWeaponTrigger>(new WeaponFireDecision(entity, behavior));

            // ── WeaponFireExecutor ──
            var spawnPoint = assembly.BulletSpawnPoint != null
                ? assembly.BulletSpawnPoint
                : go.transform;
            entity.RegisterComponent(new WeaponFireExecutor(entity, spawnPoint, assembly.BulletConfigId));

            // ── Optional SpreadComponent ──
            if (assembly.SpreadBase > 0f || assembly.SpreadMoving > 0f)
                entity.RegisterComponent(new SpreadComponent(stats));

            // ── Bridge ammo stat changes to CEventRouter for HUD ──
            var ed = entity.Get<EventDispatcherComponent>();
            if (ed != null)
            {
                ed.Subscribe<StatChangedEventData>((int)EntityEventId.StatChanged, data =>
                {
                    if (data.StatName == "AmmoCount" || data.StatName == "MagazineCapacity")
                    {
                        var ammoSystem = entity.Get<IAmmoSystem>();
                        if (ammoSystem != null)
                            CEventRouter.Instance.FireNow((int)GlobalEventId.MagazineInfoChange, ammoSystem.GetDisplayInfo());
                    }
                });

                // Fire initial ammo values
                var ammoSystem = entity.Get<IAmmoSystem>();
                if (ammoSystem != null)
                    CEventRouter.Instance.FireNow((int)GlobalEventId.MagazineInfoChange, ammoSystem.GetDisplayInfo());
            }

            go.SetActive(true);
            return entity;
        }

        private static void PopulateAmmoStats(StatComponent stats, WeaponAssembly assembly)
        {
            switch (assembly.AmmoType)
            {
                case AmmoArchetype.Magazine:
                    stats.GetOrCreate("MagazineCapacity", assembly.MagazineCapacity);
                    stats.GetOrCreate("AmmoCount", assembly.MagazineCapacity);
                    stats.GetOrCreate("ReloadTime", assembly.ReloadTime);
                    break;
                case AmmoArchetype.Heat:
                    stats.GetOrCreate("MaxHeat", assembly.MaxHeat);
                    stats.GetOrCreate("CurrentHeat", 0f);
                    stats.GetOrCreate("HeatCoolRate", assembly.HeatCoolRate);
                    stats.GetOrCreate("HeatPerShot", assembly.HeatPerShot);
                    break;
            }
        }

        private static void PopulateSpreadStats(StatComponent stats, WeaponAssembly assembly)
        {
            if (assembly.SpreadBase > 0f || assembly.SpreadMoving > 0f)
            {
                stats.GetOrCreate("SpreadBase", assembly.SpreadBase);
                stats.GetOrCreate("SpreadMoving", assembly.SpreadMoving);
            }
        }

    }
}
