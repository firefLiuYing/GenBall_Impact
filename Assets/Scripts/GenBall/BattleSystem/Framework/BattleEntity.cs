using System;
using System.Collections.Generic;
using GenBall.Framework.Entity;
using UnityEngine;
using Yueyn.Main;

namespace GenBall.BattleSystem.Framework
{
    public class BattleEntity : MonoBehaviour
    {
        private readonly Dictionary<Type, object> _components = new();

        /// <summary>
        /// Register a component by its concrete type. Auto-registers IEntityFrameUpdate/IEntityLogicUpdate.
        /// </summary>
        public void RegisterComponent<T>(T component) where T : class
        {
            RegisterByType(typeof(T), component);
        }

        /// <summary>
        /// Register the same component instance under an additional type key (interface or base class).
        /// Use when a component needs to be retrieved by an interface via Get/Iinterface/ or TryGet.
        /// Does not double-register IEntityFrameUpdate/IEntityLogicUpdate for the same instance.
        /// </summary>
        public void RegisterComponentAs<TInterface>(object component) where TInterface : class
        {
            RegisterByType(typeof(TInterface), component);
        }

        // Keep registration order on reactivation. A component may also be registered
        // under one or more interfaces, but must only tick once.
        private readonly List<object> _updaters = new();
        private IEntityUpdateSystem _updates;

        private void RegisterByType(Type type, object component)
        {
            if (_components.TryGetValue(type, out var previous) && ReferenceEquals(previous, component))
                return;
            _components[type] = component;
            if (previous != null && !_components.ContainsValue(previous) && _updaters.Remove(previous))
                Detach(previous);

            if (component is not IEntityFrameUpdate && component is not IEntityLogicUpdate) return;
            if (_updaters.Contains(component)) return;
            _updaters.Add(component);
            if (isActiveAndEnabled) Attach(component);
        }

        private void Attach(object component)
        {
            _updates ??= SystemRepository.Instance.GetSystem<IEntityUpdateSystem>();
            if (component is IEntityFrameUpdate frame) _updates?.AddFrameUpdate(frame);
            if (component is IEntityLogicUpdate logic) _updates?.AddLogicUpdate(logic);
        }

        private void Detach(object component)
        {
            if (component is IEntityFrameUpdate frame) _updates?.RemoveFrameUpdate(frame);
            if (component is IEntityLogicUpdate logic) _updates?.RemoveLogicUpdate(logic);
        }

        private void OnEnable()
        {
            foreach (var component in _updaters) Attach(component);
        }

        private void OnDisable()
        {
            Get<GenBall.Enemy.OrbisAttack>()?.Cancel();
            Get<GenBall.Enemy.PlayerRestraint>()?.Release();
            foreach (var component in _updaters) Detach(component);
            _updates = null;
        }

        /// <summary>Get a registered component by type. Returns null if not found.</summary>
        public T Get<T>() where T : class
        {
            _components.TryGetValue(typeof(T), out var component);
            return component as T;
        }

        /// <summary>Try to get a registered component by type.</summary>
        public bool TryGet<T>(out T component) where T : class
        {
            if (_components.TryGetValue(typeof(T), out var obj))
            {
                component = obj as T;
                return true;
            }
            component = null;
            return false;
        }

        /// <summary>Check if a component type is registered.</summary>
        public bool Has<T>() where T : class
        {
            return _components.ContainsKey(typeof(T));
        }

        private void OnDestroy()
        {
            // OnDisable already detached the updates.
            if (_components.TryGetValue(typeof(EnemyDecisionLayer), out var layer) && layer is EnemyDecisionLayer decisionLayer)
                decisionLayer.Cleanup();

            // Clean up PlayerDecisionLayer's CEventRouter subscriptions
            if (_components.TryGetValue(typeof(PlayerDecisionLayer), out var playerLayer) && playerLayer is PlayerDecisionLayer playerDl)
                playerDl.Cleanup();

            _updaters.Clear();
            _components.Clear();
        }
    }
}
