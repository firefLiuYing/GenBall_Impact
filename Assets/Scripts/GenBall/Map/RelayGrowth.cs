using System;
using System.Collections.Generic;

namespace GenBall.Map
{
    [Flags]
    public enum RelaySkill { None = 0, Core = 1, Barrier = 2, Power = 4 }

    public readonly struct RelayNode
    {
        public readonly RelaySkill Id, Requires;
        public readonly string Name, Effect;
        public readonly int Circular, Lost;

        public RelayNode(RelaySkill id, RelaySkill requires, string name, string effect, int circular, int lost = 0)
        {
            Id = id;
            Requires = requires;
            Name = name;
            Effect = effect;
            Circular = circular;
            Lost = lost;
        }
    }

    // Prices and exchange rate are part of the V2 save contract.
    public readonly struct RelayGrowth
    {
        public const int PerKill = 10;
        public const int HealthBonus = 20, ArmorBonus = 50, DamagePercent = 40;
        public static readonly IReadOnlyList<RelayNode> Nodes = Array.AsReadOnly(new[]
        {
            new RelayNode(RelaySkill.Core, RelaySkill.None, "生命扩容", $"生命上限 +{HealthBonus}", 10),
            new RelayNode(RelaySkill.Barrier, RelaySkill.Core, "护甲加固", $"护甲上限 +{ArmorBonus}", 20),
            new RelayNode(RelaySkill.Power, RelaySkill.Core, "火力强化", $"常规枪伤害 +{DamagePercent}%", 20, 1)
        });

        public readonly int Pending, Circular, Lost;
        public readonly RelaySkill Skills;
        public int Income => Pending * PerKill;
        public bool Has(RelaySkill skill) => (Skills & skill) == skill;

        public RelayGrowth(int pending, int circular, int lost, RelaySkill skills)
        {
            Pending = pending;
            Circular = circular;
            Lost = lost;
            Skills = skills;
        }

        public RelayGrowth CreditKill() => new(Pending + 1, Circular, Lost, Skills);
        public RelayGrowth Collect() => new(Pending, Circular, Lost + 1, Skills);

        // Both previews and commits start with the live state, never a cached quote.
        public bool TrySettle(RelaySkill purchase, out RelayGrowth next, out string error)
        {
            next = this;
            error = null;
            int available = Circular + Income;
            if (purchase == RelaySkill.None)
            {
                next = new RelayGrowth(0, available, Lost, Skills);
                return true;
            }

            foreach (var node in Nodes)
            {
                if (node.Id != purchase) continue;
                if (Has(purchase)) error = "已解锁";
                else if (!Has(node.Requires)) error = "需先解锁生命扩容";
                else if (available < node.Circular) error = $"还差 {node.Circular - available} 圆形数据";
                else if (Lost < node.Lost) error = "缺少失落数据，请在检修站拾取";
                else
                {
                    next = new RelayGrowth(0, available - node.Circular, Lost - node.Lost, Skills | purchase);
                    return true;
                }
                return false;
            }
            error = "无效技能";
            return false;
        }

        // This route has exactly two income sources and no refunds or repeatable purchases.
        public bool ValidSave(int kills, bool collected)
        {
            int circular = kills * PerKill, lost = collected ? 1 : 0;
            var remaining = Skills;
            foreach (var node in Nodes)
            {
                if (!Has(node.Id)) continue;
                if (!Has(node.Requires)) return false;
                remaining &= ~node.Id;
                circular -= node.Circular;
                lost -= node.Lost;
            }
            return remaining == RelaySkill.None && Pending == 0 && Circular >= 0 && Lost >= 0 &&
                   Circular == circular && Lost == lost;
        }
    }
}
