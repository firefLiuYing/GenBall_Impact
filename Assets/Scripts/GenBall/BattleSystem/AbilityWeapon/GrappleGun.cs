using GenBall.BattleSystem.Command;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Mover;
using GenBall.Enemy;
using GenBall.Enemy.Visual;
using GenBall.Player;
using UnityEngine;

namespace GenBall.BattleSystem.AbilityWeapon
{
    internal sealed class GrappleGun : FieldAbility
    {
        public override AbilityWeaponId Id => AbilityWeaponId.Grapple;
        public override string DisplayName => "连理之枪";
        public override float CooldownSeconds => 5;
        public override string Hint => !_line ? "连理    左键锁定球或墙面 · Tab 收枪" :
            (_light ? "连理    拉回轻球" : "连理    牵引自身") + (_pulling ? "中" : " · 再按左键确认") + " · 右键取消";
        private LineRenderer _line;
        private Transform _target;
        private RigidbodyMover _moving;
        private OrbisControl _lightOrb;
        private Vector3 _anchor;
        private bool _light, _pulling;
        private float _remaining;

        public override void HandlePrimary(ButtonState state)
        {
            if (state != ButtonState.Down || _pulling || IsExhausted) return;
            if (_line)
            {
                if (!_target) { IsExhausted = true; return; }
                if (_light)
                {
                    if (!_lightOrb.Take(OrbState.Tethered)) { IsExhausted = true; return; }
                }
                else Player.Get<PlayerDecisionLayer>().BeingPulled = true;
                _pulling = true;
                _remaining = 1.3f;
                return;
            }

            var aim = Aim;
            if (!Physics.Raycast(aim.position, aim.forward, out var hit, 14,
                OrbisAttack.World | LayerMask.GetMask("Orbis"), QueryTriggerInteraction.Ignore)) return;
            var entity = hit.collider.GetComponentInParent<BattleEntity>();
            var orb = entity ? entity.Get<OrbisControl>() : null;
            if (entity && orb == null) return;
            _light = orb != null && orb.Weight < 2;
            _lightOrb = _light ? orb : null;
            _moving = (_light ? entity : Player).GetComponent<RigidbodyMover>();
            _target = entity ? entity.transform : hit.collider.transform;
            _anchor = _target.InverseTransformPoint(entity ? entity.transform.position : hit.point);
            _line = CombatLine.Create(Effect.transform, _light ? Color.cyan : Color.yellow, .045f);
            _remaining = 4;
        }

        public override void LogicUpdate(float dt)
        {
            if (!_line || IsExhausted) return;
            if (!_target || !_target.gameObject.activeInHierarchy || (_remaining -= dt) <= 0 ||
                Player.Get<CommandDispatcherComponent>().ActiveCommand is DashCommand or StunCommand ||
                (_pulling && _light && _lightOrb.State != OrbState.Tethered))
            {
                IsExhausted = true;
                return;
            }
            var aim = Aim;
            var end = _target.TransformPoint(_anchor);
            CombatLine.Segment(_line, aim.position + aim.forward * .6f - aim.up * .2f + aim.right * .2f, end);
            var delta = Vector3.ProjectOnPlane(end - Player.transform.position, Vector3.up);
            if (delta.magnitude > 15 || Physics.Linecast(aim.position, Vector3.MoveTowards(end, aim.position, .1f),
                OrbisAttack.World, QueryTriggerInteraction.Ignore))
            {
                IsExhausted = true;
                return;
            }
            if (!_pulling) return;
            var direction = (_light ? -delta : delta).normalized;
            if (delta.magnitude <= 1.45f || Physics.SphereCast(_moving.transform.position, .36f, direction,
                out _, .45f, OrbisAttack.World, QueryTriggerInteraction.Ignore))
            {
                if (_light && delta.magnitude <= 1.45f)
                    _target.GetComponent<BattleEntity>().Get<CommandDispatcherComponent>().Issue(new StunCommand(.8f));
                IsExhausted = true;
                return;
            }
            _moving.SetVelocity(direction * 13 + Vector3.up * _moving.Velocity.y);
        }

        public override void Deactivate()
        {
            if (_pulling && _light) _lightOrb.Release(OrbState.Tethered);
            if (_pulling && !_light && Player)
            {
                Player.Get<PlayerDecisionLayer>().BeingPulled = false;
                if (_moving && Player.Get<CommandDispatcherComponent>().ActiveCommand is not DashCommand)
                    _moving.SetVelocity(Vector3.up * _moving.Velocity.y);
            }
            _line = null;
            _target = null;
            _lightOrb = null;
            _pulling = false;
            base.Deactivate();
        }
    }
}
