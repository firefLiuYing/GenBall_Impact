using GenBall.BattleSystem;
using GenBall.BattleSystem.Command;
using GenBall.BattleSystem.Executors;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Mover;
using GenBall.Enemy.Detect;
using GenBall.Enemy.Visual;
using GenBall.Framework.Entity;
using UnityEngine;
using Yueyn.Main;

namespace GenBall.Enemy
{
    // Uses the same AttackCommand, spacing, interruption and target selection as a blue dash.
    public sealed class OrbisAttack : IAttack, IEntityLogicUpdate
    {
        private enum Phase { Idle, Waiting, Warning, Holding, Recover }
        private readonly BattleEntity _entity;
        private readonly OrbisKind _kind;
        private readonly EnemyDetector _detector;
        private readonly float _spacing;
        private readonly RigidbodyMover _mover;
        private LineRenderer _edge, _timer;
        private Phase _phase;
        private Vector3 _center;
        private float _remaining;
        private PlayerRestraint _prey;
        public bool Warning => _phase == Phase.Warning;
        public string Threat(Vector3 position)
        {
            if (!Warning || !Inside(_center, position, Radius)) return null;
            return _kind switch
            {
                OrbisKind.Bomber => "自爆锁定 · 退出红圈",
                OrbisKind.Acid => "酸液落点 · 离开绿圈",
                _ => "捕食锁定 · 侧移出紫圈"
            };
        }
        public bool IsAttacking => _phase != Phase.Idle;
        public const float AcidRadius = 1.85f;
        public static float Range(OrbisKind kind, float blue) => kind switch
        {
            OrbisKind.Bomber => 2.6f,
            OrbisKind.Acid => 12f,
            OrbisKind.Devourer => 3.6f,
            _ => blue
        };
        private float Radius => _kind == OrbisKind.Bomber ? 3.4f : _kind == OrbisKind.Acid ? AcidRadius : 1.6f;
        private float Duration => _kind == OrbisKind.Bomber ? 1.35f : .95f;
        internal static readonly int World = ~LayerMask.GetMask("Orbis", "OrbisAttack", "Player", "Barrier", "FirstPersonWeapon");

        public OrbisAttack(BattleEntity entity, OrbisKind kind, EnemyDetector detector, float spacing)
        {
            _entity = entity;
            _kind = kind;
            _detector = detector;
            _spacing = spacing;
            _mover = entity.GetComponent<RigidbodyMover>();
        }

        public void Attack(AttackCommand command)
        {
            if (!IsAttacking && _entity.isActiveAndEnabled && !_entity.Get<OrbisControl>().Controlled)
                _phase = Phase.Waiting;
        }

        public void Cancel()
        {
            _prey?.Release();
            _prey = null;
            if (_edge) _edge.enabled = _timer.enabled = false;
            _phase = Phase.Idle;
        }

        public void LogicUpdate(float dt)
        {
            if (!IsAttacking) return;
            if (!_entity.isActiveAndEnabled || !_detector.HasTarget ||
                _entity.Get<DamageReceiverComponent>().IsDead)
            {
                Cancel();
                return;
            }

            var target = _detector.CurrentTarget.GetComponent<BattleEntity>();
            var origin = _entity.transform.position;
            if (_phase == Phase.Waiting)
            {
                if (!_detector.InAttackRange) { Cancel(); return; }
                if (!EnemyDashExecutor.TryReserve(target, _spacing)) return;
                var point = _kind == OrbisKind.Bomber ? origin : target.transform.position;
                if (!Physics.Raycast(point + Vector3.up, Vector3.down, out var ground, 8, World, QueryTriggerInteraction.Ignore))
                {
                    Cancel();
                    return;
                }
                _center = ground.point + Vector3.up * .06f;
                _mover.SetVelocity(Vector3.zero);
                _phase = Phase.Warning;
                _remaining = Duration;
                if (!_edge)
                {
                    Color color = _kind == OrbisKind.Bomber ? new Color(1,.24f,.04f) :
                        _kind == OrbisKind.Acid ? AcidPool.Tint : new Color(.87f,.29f,1);
                    _edge = CombatLine.Create(_entity.transform, color, .12f, true);
                    _timer = CombatLine.Create(_entity.transform, Color.white, .055f, true);
                }
                _edge.enabled = _timer.enabled = true;
                CombatLine.Ring(_edge, _center, Radius, Vector3.up);
            }

            _remaining -= dt;
            if (Warning) CombatLine.Ring(_timer, _center, Radius * Mathf.Clamp01(_remaining / Duration), Vector3.up);
            if (_remaining > 0) return;
            if (_phase == Phase.Recover) { Cancel(); return; }
            if (_phase == Phase.Holding)
            {
                _prey.Release(true);
                _prey = null;
                _phase = Phase.Recover;
                _remaining = 2;
                return;
            }

            _edge.enabled = _timer.enabled = false;
            _phase = Phase.Recover;
            _remaining = 2.3f;
            var player = target.transform.position;
            if (_kind == OrbisKind.Acid)
            {
                if (!Physics.Linecast(origin, _center, World, QueryTriggerInteraction.Ignore))
                    AcidPool.Spit(_entity.gameObject, target, origin, _center);
                return;
            }

            bool hit = Inside(_center, player, Radius) &&
                !Physics.Linecast(origin, player, World, QueryTriggerInteraction.Ignore);
            if (_kind == OrbisKind.Bomber)
            {
                var burst = CombatLine.Create(null, new Color(1, .56f, .05f, .86f), .65f, true);
                CombatLine.Ring(burst, _center + Vector3.up * .32f, Radius, Vector3.up);
                Object.Destroy(burst.gameObject, .22f);
                if (hit) Damage(target, 40, _entity.gameObject);
                // Damage the player first so a fatal trade cannot open the victory menu.
                Damage(_entity, _entity.Get<DamageReceiverComponent>().MaxHealth, _entity.gameObject);
            }
            else if (hit && target.Get<PlayerRestraint>() is { } prey && prey.Hold(_entity))
            {
                _prey = prey;
                _phase = Phase.Holding;
                _remaining = .85f;
                Damage(target, 22, _entity.gameObject);
            }
        }

        public static bool Inside(Vector3 center, Vector3 player, float radius) =>
            Mathf.Abs(player.y - center.y) < 2.5f &&
            Vector3.ProjectOnPlane(player - center, Vector3.up).sqrMagnitude <= radius * radius;

        internal static void Damage(BattleEntity target, int amount, GameObject source)
        {
            SystemRepository.Instance.GetSystem<IDamageSystem>().ApplyDamage(
                DamageInfo.Create(target.gameObject, amount, new(), attacker: source));
        }
    }
}
