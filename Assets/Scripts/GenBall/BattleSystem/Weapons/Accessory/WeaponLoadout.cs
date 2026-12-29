using System;
using GenBall.BattleSystem.Framework;
using GenBall.Framework.Entity;

namespace GenBall.BattleSystem.Weapons.Accessory
{
    [Flags]
    public enum GunModule { None = 0, QuickReload = 1, ShieldAmp = 2, Overdrive = 4, Incendiary = 8, Choke = 16 }

    // Choices belong to the player. Only these modifier instances belong to this loadout.
    public sealed class WeaponLoadout : IEntityLogicUpdate
    {
        public const int Budget = LoadoutCatalog.Budget;
        public const int MaxStacks = LoadoutCatalog.MaxStacks;
        public const float Duration = LoadoutCatalog.Duration;
        private readonly StatComponent _player;
        private StatComponent _weapon;
        private readonly StatModifier _reload = new(ModifierType.Multiply, 1f - LoadoutCatalog.ReloadReduction / 100f);
        private readonly StatModifier _power = new(ModifierType.Multiply, 1f + LoadoutCatalog.ShieldBonus / 100f);
        private StatModifier _tempo;
        private StatModifier _damageBonus;
        public GunModule Modules { get; private set; }
        public int Stacks { get; private set; }
        public float Remaining { get; private set; }
        public bool Amplified { get; private set; }

        public WeaponLoadout(StatComponent player) => _player = player;

        public static int Cost(GunModule modules) => LoadoutCatalog.Cost(modules);

        public bool Has(GunModule module) => (Modules & module) != 0;

        public bool Apply(GunModule modules, WeaponId second = WeaponId.Rifle, bool hasBlueprints = false)
        {
            if (LoadoutCatalog.Rejection(modules, second, hasBlueprints) != null) return false;
            if (modules == Modules) return true;
            Detach();
            Modules = modules;
            if (!Has(GunModule.Overdrive)) ResetStreak();
            Attach();
            return true;
        }

        public void Bind(StatComponent weapon)
        {
            if (_weapon == weapon) return;
            Detach();
            _weapon = weapon;
            Attach();
        }

        public void SetDamageBonus(int percent)
        {
            if (_damageBonus != null) _weapon?.RemoveModifier("Damage", _damageBonus);
            // Apply growth before conditional multipliers. Combining 1.4f and 1.5f first
            // makes the pistol deal 104 instead of 105 after integer conversion.
            _damageBonus = percent == 0 ? null : new StatModifier(ModifierType.PercentAdd, percent / 100f);
            if (_damageBonus != null) _weapon?.AddModifier("Damage", _damageBonus);
        }

        private void Detach()
        {
            if (_damageBonus != null) _weapon?.RemoveModifier("Damage", _damageBonus);
            if (Has(GunModule.QuickReload)) _weapon?.RemoveModifier("ReloadTime", _reload);
            if (Amplified) _weapon?.RemoveModifier("Damage", _power);
            Amplified = false;
            if (_tempo != null) _weapon?.RemoveModifier("FireInterval", _tempo);
            _tempo = null;
        }

        private void Attach()
        {
            if (_weapon == null) return;
            if (_damageBonus != null) _weapon.AddModifier("Damage", _damageBonus);
            if (Has(GunModule.QuickReload)) _weapon.AddModifier("ReloadTime", _reload);
            RefreshShield();
            RefreshRate();
        }

        public void RefreshShield()
        {
            bool active = _weapon != null && Has(GunModule.ShieldAmp) &&
                _player.GetValue("MaxShield") > 0 && _player.GetValue("Shield") >= _player.GetValue("MaxShield");
            if (active == Amplified) return;
            Amplified = active;
            if (active) _weapon.AddModifier("Damage", _power);
            else _weapon.RemoveModifier("Damage", _power);
        }

        public void OnKill()
        {
            if (!Has(GunModule.Overdrive)) return;
            Remaining = Duration;
            if (Stacks == MaxStacks) return;
            Stacks++;
            RefreshRate();
        }

        public void LogicUpdate(float dt)
        {
            if (Stacks > 0 && (Remaining -= dt) <= 0) ResetStreak();
        }

        public void ResetStreak()
        {
            Stacks = 0;
            Remaining = 0;
            RefreshRate();
        }

        private void RefreshRate()
        {
            if (_tempo != null) _weapon?.RemoveModifier("FireInterval", _tempo);
            _tempo = Stacks == 0 ? null : new StatModifier(ModifierType.Multiply,
                1f / (1f + LoadoutCatalog.SpeedBonus * Stacks / 100f));
            if (_tempo != null) _weapon?.AddModifier("FireInterval", _tempo);
        }
    }
}
