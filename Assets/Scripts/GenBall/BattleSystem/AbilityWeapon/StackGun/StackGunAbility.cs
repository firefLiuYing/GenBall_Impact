using System.Collections.Generic;
using GenBall.BattleSystem.Framework;
using GenBall.Player;
using GenBall.BattleSystem.Executors;
using Yueyn.Resource;
using UnityEngine;

namespace GenBall.BattleSystem.AbilityWeapon.StackGun
{
    public class StackGunAbility : IAbilityWeapon
    {
        private readonly Stack<OrbCaptureData> _orbStack = new();
        private readonly StackGunConfig _config = Weapons.Accessory.LoadoutCatalog.StackGun;
        private BattleEntity _player;
        private Transform _body;
        private readonly Stack<GameObject> _indicators = new();
        private bool _firing;
        public int Count => _orbStack.Count;
        public int Capacity => _config.MaxCapacity;
        public string Hint
        {
            get
            {
                var text = $"匣纳  {Count}/{Capacity}";
                foreach (var orb in _orbStack)
                    text += orb.Entity.Get<GenBall.Enemy.OrbisControl>()?.Kind switch
                    {
                        GenBall.Enemy.OrbisKind.Bomber => "  自爆",
                        GenBall.Enemy.OrbisKind.Devourer => "  吞噬",
                        GenBall.Enemy.OrbisKind.Acid => "  酸液",
                        _ => "  蓝球"
                    };
                return text + (_firing ? "    左键发射 · Tab 归还" : "    右键吸入 · 左键发射 · Tab 归还");
            }
        }
        public bool IsExhausted { get; private set; }
        public IAbilityWeaponConfig Config => _config;

        public void Activate(BattleEntity player)
        {
            Deactivate();
            _player = player;
            _firing = false;
            IsExhausted = false;

            // Reuse only the casing. Never create a second weapon entity or magazine.
            var gun = player.Get<WeaponAttackExecutor>()?.CurrentWeapon;
            if (!gun) return;
            var prefab = CResourceManager.Instance.LoadForScene<GameObject>(_config.PrefabPath);
            var model = prefab ? prefab.transform.Find(_config.ModelPath) : null;
            if (!model) return;
            _body = Object.Instantiate(model, gun.transform.parent, false);
            _body.name = "StackGun";
            _body.localPosition = new Vector3(-.06f, -.015f, .04f);
            _body.localScale = new Vector3(1.15f, 1, .78f);
        }

        public void Deactivate()
        {
            while (_orbStack.Count > 0) _orbStack.Pop().Release();
            _indicators.Clear();
            if (_body) Object.Destroy(_body.gameObject);
            _body = null;
            _player = null;
        }

        private Transform Aim => Camera.main ? Camera.main.transform : _player.transform;

        public void HandlePrimary(ButtonState state)
        {
            if (state != ButtonState.Down || !_player || Count == 0) return;
            _firing = true;
            var aim = Aim;
            if (_indicators.Count > 0) Object.Destroy(_indicators.Pop());
            OrbProjectile.Launch(_orbStack.Pop(), _player, aim.position, aim.forward, _config);
            IsExhausted = Count == 0;
        }

        public void HandleSecondary(ButtonState state)
        {
            if (state != ButtonState.Down || !_player || Count >= Capacity || _firing) return;
            var aim = Aim;
            var origin = aim.position;
            float best = Mathf.Cos(_config.AbsorbAngle * .5f * Mathf.Deg2Rad);
            BattleEntity selected = null;
            foreach (var col in Physics.OverlapSphere(origin, _config.AbsorbRadius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var entity = col.GetComponentInParent<BattleEntity>();
                if (!entity || entity == _player || !entity.isActiveAndEnabled || !entity.Has<EnemyDecisionLayer>() ||
                    entity.Get<DamageReceiverComponent>()?.IsDead != false) continue;
                var delta = col.bounds.center - origin;
                float alignment = Vector3.Dot(aim.forward, delta.normalized);
                if (alignment <= best || delta.sqrMagnitude > _config.AbsorbRadius * _config.AbsorbRadius) continue;
                if (Physics.Linecast(origin, col.bounds.center, out var hit, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<BattleEntity>() != entity) continue;
                best = alignment;
                selected = entity;
            }
            if (!selected) return;
            _orbStack.Push(new OrbCaptureData(selected));
            var visual = selected.transform.Find("Model");
            if (!_body || !visual) return;
            var token = Object.Instantiate(visual, _body, false);
            selected.Get<GenBall.Enemy.OrbisControl>()?.Paint(token);
            foreach (var part in token.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = _body.gameObject.layer;
            token.localPosition = new Vector3(Count == 1 ? -.073f : .073f, .165f, .15f);
            token.localRotation = Quaternion.identity;
            token.localScale = new Vector3(.105f, .12f, .155f);
            _indicators.Push(token.gameObject);
        }

        public void LogicUpdate(float deltaTime) { }
    }
}
