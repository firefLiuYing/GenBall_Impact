using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Weapons.Components.Ammo;
using GenBall.BattleSystem.Weapons.Components.Trigger;
using GenBall.Framework.Entity;
using GenBall.Player;

namespace GenBall.BattleSystem.Weapons.Components
{
    /// <summary>
    /// Weapon-internal Decision layer.
    /// SetTriggerState evaluates immediately on state change for point-fire weapons.
    /// LogicUpdate handles continuous FullAuto fire and cooldown/ammo ticks.
    /// </summary>
    public class WeaponFireDecision : IWeaponTrigger, IEntityLogicUpdate
    {
        private readonly BattleEntity _weapon;
        private ITriggerBehavior _behavior;
        private IAmmoSystem _ammo;

        private ButtonState _currentState = ButtonState.None;
        private float _cooldownTimer;

        private const string StatFireInterval = "FireInterval";
        private const string StatAmmo = "AmmoCount";
        private const string StatHeatPerShot = "HeatPerShot";

        private float FireInterval => _weapon.Get<StatComponent>()?.GetValue(StatFireInterval) ?? 0.1f;

        public WeaponFireDecision(BattleEntity weapon, ITriggerBehavior behavior)
        {
            _weapon = weapon;
            _behavior = behavior;
        }

        public void SetBehavior(ITriggerBehavior behavior) => _behavior = behavior;

        // ======== IWeaponTrigger ========

        public void SetTriggerState(ButtonState state)
        {
            if (_currentState == state) return;
            _currentState = state;
            Evaluate(true, 0f);
        }

        public bool IsFiring => _currentState == ButtonState.Down || _currentState == ButtonState.Hold;

        public void LogicUpdate(float deltaTime)
        {
            _cooldownTimer = System.Math.Max(0f, _cooldownTimer - deltaTime);
            if (!_weapon.gameObject.activeInHierarchy)
            {
                _currentState = ButtonState.None;
                return;
            }

            Evaluate(false, deltaTime);
        }

        private void Evaluate(bool changed, float deltaTime)
        {
            ResolveAmmo();
            if (_ammo is WeaponMagazineExecutor { IsReloading: true }) return;
            var request = _behavior?.Evaluate(_currentState, changed, deltaTime, _ammo);
            if (!request.HasValue || _cooldownTimer > 0.00001f) return;
            ExecuteFire(request.Value);
        }

        private void ExecuteFire(FireRequest request)
        {
            var stats = _weapon.Get<StatComponent>();
            if (stats == null) return;

            if (stats.HasStat(StatAmmo))
            {
                // One trigger pull spends one round, including multi-pellet shells.
                int ammo = (int)stats.GetValue(StatAmmo);
                if (ammo < 1) return;
                stats.SetBase(StatAmmo, ammo - 1);
            }
            else if (stats.HasStat(StatHeatPerShot))
            {
                // Heat weapon: check heat capacity
                if (_weapon.TryGet<HeatComponent>(out var heat))
                {
                    if (!heat.CanFire) return;
                    heat.AddHeat();
                }
            }
            // Infinite ammo: no check needed

            _cooldownTimer = FireInterval;
            _weapon.Get<WeaponFireExecutor>()?.Fire(request);
            _weapon.GetComponent<WeaponAssembly>()?.PlayShot();
        }

        private void ResolveAmmo()
        {
            if (_ammo == null)
                _weapon.TryGet<IAmmoSystem>(out _ammo);
        }

    }
}
