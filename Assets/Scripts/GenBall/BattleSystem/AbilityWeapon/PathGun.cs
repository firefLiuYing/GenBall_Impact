using System.Collections.Generic;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Mover;
using GenBall.Enemy;
using GenBall.Enemy.Visual;
using GenBall.Player;
using UnityEngine;

namespace GenBall.BattleSystem.AbilityWeapon
{
    public readonly struct FlowChannel
    {
        public const float Radius = 1.8f;
        public readonly Vector3 Start, Direction;
        public readonly float Length;

        public FlowChannel(Vector3 start, Vector3 forward, float length)
        {
            Start = start;
            Direction = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            Length = length;
        }

        public bool Contains(Vector3 position)
        {
            var delta = position - Start;
            float along = Vector3.Dot(delta, Direction);
            return along >= 0 && along < Length && Direction != Vector3.zero &&
                (delta - along * Direction).sqrMagnitude <= Radius * Radius;
        }

        public Vector3 Modify(Vector3 position, Vector3 input)
        {
            if (!Contains(position)) return input;
            float dot = Vector3.Dot(input, Direction);
            return input + Direction * (dot * (dot > 0 ? .7f : -.55f));
        }
    }

    internal sealed class PathGun : FieldAbility
    {
        public override AbilityWeaponId Id => AbilityWeaponId.Path;
        public override string DisplayName => "裁径之枪";
        public override float CooldownSeconds => 8;
        public override string Hint => _remaining > 0 ? $"裁径  {_remaining:F1}s    顺向加速 · 逆向减速 · 右键取消" :
            "裁径    左键沿视线铺设水平通道 · Tab 收枪";
        private FlowChannel _path;
        private float _remaining;
        private readonly Collider[] _nearby = new Collider[48];
        private readonly List<BattleEntity> _driven = new();
        private readonly List<LineRenderer> _rings = new();

        public override void HandlePrimary(ButtonState state)
        {
            if (state != ButtonState.Down || _remaining > 0 || IsExhausted) return;
            var start = Player.transform.position;
            var direction = Vector3.ProjectOnPlane(Aim.forward, Vector3.up).normalized;
            if (direction == Vector3.zero) return;
            float length = Physics.Raycast(start, direction, out var hit, 12, OrbisAttack.World,
                QueryTriggerInteraction.Ignore) ? hit.distance : 12;
            if (length < 2) return;
            _path = new FlowChannel(start - direction, direction, length + 1);
            _remaining = 4;
            Player.Get<PlayerDecisionLayer>().Path = this;
            for (int i = 0; i < 6; i++)
                _rings.Add(CombatLine.Create(Effect.transform, new Color(.13f, .94f, 1, .7f), .035f, true));
        }

        public Vector3 Modify(Vector3 position, Vector3 input) => _path.Modify(position, input);

        public override void LogicUpdate(float dt)
        {
            if (_remaining <= 0) return;
            _remaining -= dt;
            if (_remaining <= 0) { IsExhausted = true; return; }
            var dir = _path.Direction;
            for (int i = 0; i < _rings.Count; i++)
            {
                float along = Mathf.Repeat(i - _remaining * 2, _rings.Count) * _path.Length / _rings.Count;
                CombatLine.Ring(_rings[i], _path.Start + dir * along, FlowChannel.Radius, dir);
            }
            var count = Physics.OverlapCapsuleNonAlloc(_path.Start, _path.Start + dir * _path.Length,
                FlowChannel.Radius, _nearby, LayerMask.GetMask("Orbis"), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var orb = _nearby[i].GetComponentInParent<BattleEntity>();
                if (!orb || !_path.Contains(orb.transform.position) || _driven.Contains(orb) || Blocked(orb)) continue;
                if (orb.Get<OrbisControl>()?.Take(OrbState.Channel) == true) _driven.Add(orb);
            }
            for (int i = _driven.Count - 1; i >= 0; i--)
            {
                var orb = _driven[i];
                if (!orb || !orb.isActiveAndEnabled || orb.Get<OrbisControl>().State != OrbState.Channel ||
                    !_path.Contains(orb.transform.position) || Blocked(orb))
                {
                    if (orb) orb.Get<OrbisControl>().Release(OrbState.Channel);
                    _driven.RemoveAt(i);
                    continue;
                }
                var mover = orb.GetComponent<RigidbodyMover>();
                mover.SetVelocity(dir * 8 + Vector3.up * mover.Velocity.y);
            }
        }

        private bool Blocked(BattleEntity orb) => Physics.SphereCast(orb.transform.position, .36f, _path.Direction,
            out _, .45f, OrbisAttack.World, QueryTriggerInteraction.Ignore);

        public override void Deactivate()
        {
            if (Player) Player.Get<PlayerDecisionLayer>().Path = null;
            foreach (var orb in _driven)
                if (orb) orb.Get<OrbisControl>().Release(OrbState.Channel);
            _driven.Clear();
            _rings.Clear();
            _remaining = 0;
            base.Deactivate();
        }
    }
}
