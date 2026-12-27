using GenBall.Player;
using GenBall.BattleSystem.Command;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Weapons.Components.Ammo;
using GenBall.BattleSystem.Weapons.Components.Trigger;
using GenBall.BattleSystem.Weapons.Factory;
using GenBall.BattleSystem.Weapons;
using GenBall.BattleSystem.Weapons.Accessory;
using Yueyn.Main;
using UnityEngine;

namespace GenBall.BattleSystem.Executors
{
    /// <summary>
    /// Player-side Executor layer for weapon-related commands.
    /// Routes AttackCommand to weapon's IWeaponTrigger,
    /// ReloadCommand to weapon's WeapnMagazineExecutor.
    /// </summary>
    public class WeaponAttackExecutor : IAttack, IReload, ISwitchWeapon
    {
        private BattleEntity _weaponEntity;
        private IWeaponTrigger _trigger;
        private readonly Transform _weaponSpawnPoint;
        private readonly BattleEntity _playerEntity;

        public WeaponAttackExecutor(BattleEntity playerEntity, Transform weaponSpawnPoint)
        {
            _playerEntity = playerEntity;
            _weaponSpawnPoint = weaponSpawnPoint;
        }

        // ============ Weapon Management ============

        public void EquipWeapon(BattleEntity weaponEntity)
        {
            _weaponEntity = weaponEntity;
            _trigger = weaponEntity?.Get<IWeaponTrigger>();
            _playerEntity?.Get<WeaponVisibilityExecutor>()?.SetWeapon(weaponEntity?.gameObject);
        }

        public void UnequipWeapon()
        {
            _trigger = null;
            _weaponEntity = null;
        }

        public BattleEntity CurrentWeapon => _weaponEntity;

        // ============ IAttack ============

        public bool IsAttacking => _trigger?.IsFiring ?? false;

        public void Attack(AttackCommand cmd)
        {
            _trigger?.SetTriggerState(cmd.TriggerState);
        }

        public void Cancel()
        {
            _trigger?.SetTriggerState(ButtonState.Up);
        }

        // ============ IReload ============

        public bool IsReloading
        {
            get
            {
                if (_weaponEntity != null && _weaponEntity.TryGet<WeaponMagazineExecutor>(out var mag))
                    return mag.IsReloading;
                return false;
            }
        }

        public void Reload(ReloadCommand cmd)
        {
            if (_weaponEntity != null && _weaponEntity.TryGet<WeaponMagazineExecutor>(out var mag))
                mag.Reload();
        }

        public void CancelReload() => _weaponEntity?.Get<WeaponMagazineExecutor>()?.CancelReload();

        // ============ ISwitchWeapon ============

        private float _switchEndsAt;
        public bool IsSwitching => Time.time < _switchEndsAt;

        public bool CanSwitch => !IsSwitching && _weaponEntity != null &&
            _weaponEntity.gameObject.activeInHierarchy &&
            _playerEntity.Get<WeaponVisibilityExecutor>()?.IsTransitioning != true &&
            _playerEntity.Get<DamageReceiverComponent>()?.IsDead != true &&
            SystemRepository.Instance.GetSystem<IEvolutionSystem>()?.CanEvolve == true;

        public void SwitchWeapon(SwitchWeaponCommand cmd)
        {
            if (!CanSwitch) return;
            var evolution = SystemRepository.Instance.GetSystem<IEvolutionSystem>();
            var next = WeaponEntityFactory.Create(evolution.NextStage.weaponId, _weaponSpawnPoint);
            if (next == null) return;

            var previous = _weaponEntity;
            Cancel();
            previous.gameObject.SetActive(false);
            Object.Destroy(previous.gameObject);
            EquipWeapon(next);
            _switchEndsAt = Time.time + WeaponAssembly.EquipTime;
            next.GetComponent<WeaponAssembly>().PlayEquip();
            evolution.CurrentEvolutionLevel++;
        }
    }
}
