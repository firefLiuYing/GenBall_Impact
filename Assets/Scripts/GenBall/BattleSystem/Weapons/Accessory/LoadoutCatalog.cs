using System;
using System.Collections.Generic;
using GenBall.BattleSystem.AbilityWeapon.StackGun;

namespace GenBall.BattleSystem.Weapons.Accessory
{
    // IDs are serialized. Labels and menu order can change independently.
    public enum ModuleSlot { Utility, Core }

    public readonly struct ModuleSpec
    {
        public readonly GunModule Id;
        public readonly string Name, Effect;
        public readonly int Cost;
        public readonly ModuleSlot Slot;

        public ModuleSpec(GunModule id, string name, int cost, string effect, ModuleSlot slot = ModuleSlot.Core)
        {
            Id = id;
            Name = name;
            Cost = cost;
            Effect = effect;
            Slot = slot;
        }
    }

    public static class LoadoutCatalog
    {
        public const int Budget = 3;
        public const int ReloadReduction = 30, ShieldBonus = 50, SpeedBonus = 10;
        public const int MaxStacks = 3, Duration = 5;
        public const int BurnTicks = 5, BurnDamage = 10;
        public const float BurnInterval = .4f;

        public static readonly StackGunConfig StackGun = new();
        public static readonly IReadOnlyList<ModuleSpec> Modules = Array.AsReadOnly(new[]
        {
            new ModuleSpec(GunModule.QuickReload, "快换弹匣", 1, $"换弹时间 -{ReloadReduction}%", ModuleSlot.Utility),
            new ModuleSpec(GunModule.ShieldAmp, "稳压线圈", 2, $"满甲时伤害 +{ShieldBonus}%"),
            new ModuleSpec(GunModule.Overdrive, "超频芯片", 2, $"击杀射速 +{SpeedBonus}% · {Duration} 秒 · {MaxStacks} 层"),
            new ModuleSpec(GunModule.Incendiary, "燃烧弹芯", 2,
                $"直击灼烧 {BurnTicks * BurnInterval:0.#} 秒 · {BurnDamage} × {BurnTicks} · 可刷新"),
            new ModuleSpec(GunModule.Choke, "收束器", 1, "霰弹散布角减半", ModuleSlot.Utility)
        });

        public static string Validate(IReadOnlyList<ModuleSpec> modules)
        {
            var seen = GunModule.None;
            foreach (var spec in modules)
            {
                int bit = (int)spec.Id;
                if (bit <= 0 || (bit & (bit - 1)) != 0 || !Enum.IsDefined(typeof(GunModule), spec.Id)
                    || (seen & spec.Id) != 0) return $"配件编号无效或重复 {bit}";
                if (!Enum.IsDefined(typeof(ModuleSlot), spec.Slot) || spec.Cost < 1 || spec.Cost > Budget ||
                    string.IsNullOrWhiteSpace(spec.Name)
                    || string.IsNullOrWhiteSpace(spec.Effect)) return $"配件配置无效 {spec.Id}";
                seen |= spec.Id;
            }
            foreach (GunModule id in Enum.GetValues(typeof(GunModule)))
                if ((seen & id) != id) return $"配件缺失 {id}";
            return null;
        }

        public static string Rejection(GunModule modules, WeaponId second, bool hasBlueprints)
        {
            if (second != WeaponId.Rifle && second != WeaponId.Shotgun) return "二阶枪型无效";
            if (!hasBlueprints && (second == WeaponId.Shotgun || (modules & GunModule.Choke) != 0))
                return "请先在检修站领取蓝图";
            if (Cost(modules) > Budget) return "负载超限，请先卸下一件配件";
            if ((modules & GunModule.Choke) != 0 && second != WeaponId.Shotgun)
                return "收束器仅兼容霰弹枪，请先卸下收束器";
            int occupied = 0;
            foreach (var module in Modules)
            {
                if ((modules & module.Id) == 0) continue;
                int slot = 1 << (int)module.Slot;
                if ((occupied & slot) != 0) return module.Slot == ModuleSlot.Utility
                    ? "槽位冲突，快换弹匣与收束器只能选一件" : "槽位冲突，核心槽只能装一件";
                occupied |= slot;
            }
            return null;
        }

        public static int Cost(GunModule selection)
        {
            int cost = 0;
            foreach (var spec in Modules)
                if ((selection & spec.Id) != 0)
                {
                    cost += spec.Cost;
                    selection &= ~spec.Id;
                }
            return selection == GunModule.None ? cost : int.MaxValue;
        }
    }
}
