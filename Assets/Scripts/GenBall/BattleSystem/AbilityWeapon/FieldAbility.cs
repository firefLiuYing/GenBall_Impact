using GenBall.BattleSystem.Executors;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Weapons.Accessory;
using GenBall.Player;
using UnityEngine;
using Yueyn.Resource;

namespace GenBall.BattleSystem.AbilityWeapon
{
    internal abstract class FieldAbility : IAbilityWeapon, IAbilityWeaponConfig
    {
        protected BattleEntity Player;
        protected Transform Aim => Camera.main ? Camera.main.transform : Player.transform;
        protected Transform Body;
        protected GameObject Effect;
        public abstract AbilityWeaponId Id { get; }
        public abstract string DisplayName { get; }
        public abstract string Hint { get; }
        public abstract float CooldownSeconds { get; }
        public string IconResourcePath => LoadoutCatalog.StackGun.IconResourcePath;
        public IAbilityWeaponConfig Config => this;
        public bool IsExhausted { get; protected set; }

        public void Activate(BattleEntity player)
        {
            Player = player;
            IsExhausted = false;
            Effect = new GameObject(DisplayName);
            Effect.transform.SetParent(player.transform, false);
            var config = LoadoutCatalog.StackGun;
            var prefab = CResourceManager.Instance.LoadForScene<GameObject>(config.PrefabPath);
            var model = prefab ? prefab.transform.Find(config.ModelPath) : null;
            var gun = player.Get<WeaponAttackExecutor>()?.CurrentWeapon;
            if (!model || !gun) return;
            Body = Object.Instantiate(model, gun.transform.parent, false);
            Body.localScale = Id == AbilityWeaponId.Grapple ? new Vector3(.8f, .85f, 1.1f) : new Vector3(1.2f, .72f, .85f);
        }

        public virtual void Deactivate()
        {
            if (Effect) Object.Destroy(Effect);
            if (Body) Object.Destroy(Body.gameObject);
            Player = null;
        }

        public abstract void HandlePrimary(ButtonState state);
        public virtual void HandleSecondary(ButtonState state)
        {
            if (state == ButtonState.Down) IsExhausted = true;
        }
        public abstract void LogicUpdate(float deltaTime);
    }
}
