using GenBall.BattleSystem.Bullets;
using UnityEngine;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Weapons.Components.Trigger;
using GenBall.Player;

namespace GenBall.BattleSystem.Weapons
{
    /// <summary>
    /// Placed on a weapon prefab to define which components the weapon BattleEntity
    /// should be assembled with, and their parameters.
    /// The WeaponEntityFactory reads this to assemble the weapon at runtime.
    /// </summary>
    public class WeaponAssembly : MonoBehaviour
    {
        [Header("Archetype")]
        public WeaponArchetype Archetype = WeaponArchetype.SemiAutoPistol;
        public AmmoArchetype AmmoType = AmmoArchetype.Magazine;

        [Header("Trigger — SemiAuto / FullAuto common")]
        public float Damage = 10f;
        public float FireInterval = 0.1f;

        [Header("Trigger — Shotgun")]
        public int ShotgunPelletCount = 8;
        public float ShotgunSpreadAngle = 15f;

        [Header("Trigger — Charge")]
        public float ChargeMaxTime = 2f;
        public float ChargeMaxDamageMult = 3f;

        [Header("Spread")]
        public float SpreadBase;
        public float SpreadMoving = 5f;

        [Header("Ammo — Magazine")]
        public int MagazineCapacity = 30;
        public float ReloadTime = 2f;

        [Header("Ammo — Heat")]
        public float MaxHeat = 100f;
        public float HeatPerShot = 10f;
        public float HeatCoolRate = 20f;

        [Header("References")]
        public Transform BulletSpawnPoint;

        [Header("Bullet")]
        public BulletId BulletConfigId = BulletId.RayBullet;
        public float BulletSpeed = 50f;
        public float BulletRadius = 0.15f;

        [Header("First-person animation")]
        [Min(0)] public float KickDistance = 0.045f;
        [Min(0.01f)] public float ReturnTime = 0.12f;
        public const float EquipTime = 0.35f;

        private Vector3 _restPosition;
        private float _kick;
        private float _equip;

        private void Awake() => _restPosition = transform.localPosition;

        public void PlayEquip() => _equip = 1f;
        public void PlayShot() => _kick = 1f;

        private void LateUpdate()
        {
            if (_kick <= 0f && _equip <= 0f) return;
            _kick = Mathf.MoveTowards(_kick, 0f, Time.deltaTime / ReturnTime);
            _equip = Mathf.MoveTowards(_equip, 0f, Time.deltaTime / EquipTime);
            transform.localPosition = _restPosition + Vector3.back * (KickDistance * _kick * _kick)
                + Vector3.down * (0.36f * _equip * _equip);
        }

        private void OnDisable()
        {
            GetComponent<BattleEntity>()?.Get<IWeaponTrigger>()?.SetTriggerState(ButtonState.None);
            _kick = _equip = 0f;
            transform.localPosition = _restPosition;
        }
    }

    public enum WeaponArchetype
    {
        SemiAutoPistol,
        FullAutoRifle,
        Shotgun,
        ChargeLaser
    }

    public enum AmmoArchetype
    {
        Magazine,
        Heat,
        Infinite
    }
}
