using GenBall.BattleSystem;
using GenBall.BattleSystem.Framework;
using GenBall.Event;
using UnityEngine;
using Yueyn.Event;
using Yueyn.Main;

namespace GenBall.CombatState
{
    public class CombatStateSystem : ICombatStateSystem, ILogicUpdate
    {
        private float _lastCombatTime;
        private bool _wasInCombat;
        private bool _encounter;
        private EventDispatcherComponent _events;

        public bool IsInCombat => _encounter || Time.time - _lastCombatTime < CombatTimeoutSeconds;
        public float CombatTimeoutSeconds { get; set; } = 5f;
        public SystemScope LogicUpdateScope => SystemScope.Game;

        public void Init() { }
        public void UnInit() => BindPlayer(null);

        public void BindPlayer(BattleEntity player)
        {
            _events?.Unsubscribe<HealthChangedEventData>((int)EntityEventId.HealthChanged, OnHealth);
            _events = player ? player.Get<EventDispatcherComponent>() : null;
            _events?.Subscribe<HealthChangedEventData>((int)EntityEventId.HealthChanged, OnHealth);
            _encounter = _wasInCombat = false;
            _lastCombatTime = float.NegativeInfinity;
        }

        private void OnHealth(HealthChangedEventData change)
        {
            if (change.DamageSource) _lastCombatTime = Time.time;
        }

        public void SetEncounter(bool active)
        {
            _encounter = active;
            if (!active) _lastCombatTime = float.NegativeInfinity;
            LogicUpdate(0);
        }

        public void LogicUpdate(float deltaTime)
        {
            bool combat = IsInCombat;
            if (_wasInCombat && !combat) CEventRouter.Instance.FireNow((int)GlobalEventId.CombatStateChanged);
            _wasInCombat = combat;
        }
    }
}
