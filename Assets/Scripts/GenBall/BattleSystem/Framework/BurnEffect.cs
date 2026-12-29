using GenBall.Framework.Entity;
using GenBall.BattleSystem.Weapons.Accessory;
using UnityEngine;
using Yueyn.Main;

namespace GenBall.BattleSystem.Framework
{
    // Registered on each enemy. Capturing that entity suspends its updates.
    public sealed class BurnEffect : IEntityLogicUpdate
    {
        public const string Tag = "Burn";
        public const int Ticks = LoadoutCatalog.BurnTicks, Damage = LoadoutCatalog.BurnDamage;
        public const float Interval = LoadoutCatalog.BurnInterval;
        private readonly BattleEntity _target;
        private GameObject _source;
        private float _elapsed;
        public int Remaining { get; private set; }

        public BurnEffect(BattleEntity target) => _target = target;

        public void Ignite(GameObject source)
        {
            if (!source || !_target || _target.Get<DamageReceiverComponent>()?.IsDead != false) return;
            // Refresh without delaying the next tick during sustained fire.
            if (Remaining == 0 || _source != source) _elapsed = 0;
            _source = source;
            Remaining = Ticks;
        }

        public void LogicUpdate(float deltaTime)
        {
            if (Remaining == 0 || !_target || !_target.isActiveAndEnabled) return;
            if (!_source || _target.Get<DamageReceiverComponent>().IsDead)
            {
                Remaining = 0;
                return;
            }

            _elapsed += deltaTime;
            while (Remaining > 0 && _elapsed >= Interval)
            {
                _elapsed -= Interval;
                Remaining--;
                var system = SystemRepository.Instance.GetSystem<IDamageSystem>();
                system?.ApplyDamage(DamageInfo.Create(_target.gameObject, Damage, new() { Tag }, attacker: _source));
                if (!_target || !_target.isActiveAndEnabled || _target.Get<DamageReceiverComponent>().IsDead) break;
            }
            if (Remaining == 0) _source = null;
        }
    }
}
