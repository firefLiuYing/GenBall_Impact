using GenBall.BattleSystem.Framework;
using GenBall.Event;
using GenBall.Framework.Entity;
using Yueyn.Event;

namespace GenBall.BattleSystem.Weapons.Components.Ammo
{
    /// <summary>
    /// Manages magazine reload as a state machine. AmmoCount/MagazineCapacity/ReloadTime
    /// live in StatComponent. WeaponFireDecision reads AmmoCount directly.
    /// </summary>
    public class WeaponMagazineExecutor : IAmmoSystem, IEntityLogicUpdate
    {
        private readonly BattleEntity _weapon;
        private bool _isReloading;
        private float _reloadTimer;

        private const string StatAmmo = "AmmoCount";
        private const string StatCapacity = "MagazineCapacity";
        private const string StatReloadTime = "ReloadTime";

        public WeaponMagazineExecutor(BattleEntity weapon)
        {
            _weapon = weapon;
        }

        private StatComponent Stats => _weapon?.Get<StatComponent>();
        private int Ammo => (int)(Stats?.GetValue(StatAmmo) ?? 0);
        private int Capacity => (int)(Stats?.GetValue(StatCapacity) ?? 0);
        private float ReloadDuration => Stats?.GetValue(StatReloadTime) ?? 2f;

        // Called by WeaponAttackExecutor on ReloadCommand
        public void Reload()
        {
            if (_isReloading) return;
            if (Ammo >= Capacity) return;
            _isReloading = true;
            _reloadTimer = 0f;

            // Notify HUD immediately so the UI shows reload-in-progress state
            CEventRouter.Instance.FireNow((int)GlobalEventId.MagazineInfoChange, GetDisplayInfo());
        }

        public bool IsReloading => _isReloading;

        public void CancelReload()
        {
            if (!_isReloading) return;
            _isReloading = false;
            _reloadTimer = 0f;
            CEventRouter.Instance.FireNow((int)GlobalEventId.MagazineInfoChange, GetDisplayInfo());
        }

        public void Refill()
        {
            _isReloading = false;
            _reloadTimer = 0f;
            Stats?.SetBase(StatAmmo, Capacity);
            CEventRouter.Instance.FireNow((int)GlobalEventId.MagazineInfoChange, GetDisplayInfo());
        }

        // ======== IEntityLogicUpdate ========

        public void LogicUpdate(float deltaTime)
        {
            if (!_isReloading) return;

            _reloadTimer += deltaTime;
            if (_reloadTimer >= ReloadDuration)
            {
                _isReloading = false;
                Stats?.SetBase(StatAmmo, Capacity);
            }
        }

        // ======== IAmmoSystem ========

        public AmmoDisplayInfo GetDisplayInfo()
        {
            return new AmmoDisplayInfo
            {
                Type = _isReloading ? AmmoDisplayType.Charge : AmmoDisplayType.Magazine,
                CurrentValue = Ammo,
                MaxValue = Capacity,
                NormalizedValue = Capacity > 0 ? (float)Ammo / Capacity : 0f
            };
        }
    }
}
