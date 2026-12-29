using GenBall.Enemy;
using System.Collections.Generic;
using GenBall.BattleSystem;
using GenBall.BattleSystem.Command;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Mover;
using GenBall.Enemy.Attack;
using GenBall.Enemy.Detect;
using GenBall.Enemy.Visual;
using GenBall.Framework.Entity;
using UnityEngine;
using Yueyn.Main;

namespace GenBall.BattleSystem.Executors
{
    /// <summary>
    /// Wait for a turn, telegraph, lock on, dash, then recover on the ground.
    /// Hit detection uses the ball's actual radius and a sweep per physics step.
    /// </summary>
    public class EnemyDashExecutor : IAttack, IEntityLogicUpdate
    {
        public enum Phase { Idle, Prepare, Fly, Charge, Dash, Rebound, Waiting, Recover }
        public Phase CurrentPhase => _state;

        // One timer per target. It pauses with gameplay and goes away with the player.
        private sealed class AttackSpacing : IEntityLogicUpdate
        {
            public float Remaining;
            public void LogicUpdate(float deltaTime) => Remaining = Mathf.Max(0f, Remaining - deltaTime);
        }

        private readonly RigidbodyMover _mover;
        private readonly BattleEntity _entity;
        private readonly EnemyConfigSo _config;
        private readonly EnemyDetector _detector;
        private readonly AttackTrigger _attackTrigger;
        private readonly Barrier _barrier;

        private Phase _state = Phase.Idle;
        private float _recoveryTime;

        // Prepare state
        private float _prepareTimer;
        private Vector3 _targetPos;
        private float _targetFlyHeight;

        // Fly state
        private float _flyElapsed;

        // Charge state
        private float _chargeTimer;
        private LineRenderer _lockLine;

        // Dash state
        private Vector3 _dashDirection;
        private Vector3 _dashStartPos;
        private const float MaxDashDistance = 8f;

        // Hardcoded constants (not yet in config)
        private const float UppingSpeed = 5f;
        public const float FlyMaxTime = 0.5f;

        // Ground detection
        private readonly SphereCollider _cachedCollider;
        private static readonly int PlayerMask = LayerMask.GetMask("Player");
        private static readonly int CollisionMask = ~LayerMask.GetMask("Orbis", "OrbisAttack", "Barrier");

        public bool IsAttacking => _state != Phase.Idle;

        // The barrier and attack trigger can also be spheres, and can precede the body.
        public static SphereCollider FindBody(Component root)
        {
            foreach (var sphere in root.GetComponentsInChildren<SphereCollider>())
            {
                if (sphere.enabled && !sphere.isTrigger && !sphere.GetComponent<Barrier>() &&
                    !sphere.GetComponent<AttackTrigger>())
                    return sphere;
            }
            return null;
        }

        public EnemyDashExecutor(RigidbodyMover mover, BattleEntity entity,
            EnemyConfigSo config, EnemyDetector detector,
            AttackTrigger attackTrigger, Barrier barrier)
        {
            _mover = mover;
            _entity = entity;
            _config = config;
            _detector = detector;
            _attackTrigger = attackTrigger;
            _barrier = barrier;
            _cachedCollider = FindBody(entity);
        }

        public void Attack(AttackCommand command)
        {
            if (_state != Phase.Idle || !_cachedCollider)
                return;

            TransitionTo(Phase.Waiting);
        }

        public void Cancel()
        {
            TransitionTo(Phase.Idle);
        }

        public void LogicUpdate(float deltaTime)
        {
            if (!IsAttacking) return;
            // A death or deactivation can occur earlier in the same logic snapshot.
            if (!_entity.isActiveAndEnabled || !_cachedCollider || !_cachedCollider.enabled ||
                (!_detector.HasTarget && _state != Phase.Rebound && _state != Phase.Recover))
            {
                Cancel();
                return;
            }

            switch (_state)
            {
                case Phase.Waiting:
                    WaitForOpening();
                    break;

                case Phase.Prepare:
                    UpdatePrepare(deltaTime);
                    break;

                case Phase.Fly:
                    UpdateFly(deltaTime);
                    break;

                case Phase.Charge:
                    UpdateCharge(deltaTime);
                    break;

                case Phase.Dash:
                    UpdateDash(deltaTime);
                    break;

                case Phase.Rebound:
                    if (_mover.Velocity.y <= 0f && GroundDetection())
                        TransitionTo(Phase.Recover);
                    break;

                case Phase.Recover:
                    _recoveryTime -= deltaTime;
                    if (_recoveryTime <= 0f) TransitionTo(Phase.Idle);
                    break;
            }
        }

        // ================================================================
        // TRANSITIONS
        // ================================================================

        private void TransitionTo(Phase newState)
        {
            // Exit current state
            switch (_state)
            {
                case Phase.Charge:
                    if (_lockLine) _lockLine.enabled = false;
                    break;
                case Phase.Fly:
                    _mover.SetVelocity(Vector3.zero);
                    break;

                case Phase.Dash:
                    if (_attackTrigger != null) _attackTrigger.OnHit -= OnHitTarget;
                    _attackTrigger?.StopDetect();
                    _barrier?.SetColliderEnable(true);
                    _mover.SetVelocity(Vector3.zero);
                    _mover.UseGravity = true;
                    break;

                case Phase.Rebound:
                    _mover.SetVelocity(Vector3.zero);
                    break;
            }

            _state = newState;

            // Enter new state
            switch (newState)
            {
                case Phase.Idle:
                    // Stun can interrupt Fly or Charge before Dash gets a chance to clean up.
                    _mover.UseGravity = true;
                    break;

                case Phase.Prepare:
                    EnterPrepare();
                    break;

                case Phase.Fly:
                    EnterFly();
                    break;

                case Phase.Charge:
                    EnterCharge();
                    break;

                case Phase.Dash:
                    EnterDash();
                    break;

                case Phase.Rebound:
                    EnterRebound();
                    break;

                case Phase.Recover:
                    _recoveryTime = _config.landingRecovery;
                    break;
            }
        }

        // ================================================================
        // STATE ENTERS
        // ================================================================

        private void EnterPrepare()
        {
            _mover.UseGravity = true;
            _prepareTimer = 0f;
        }

        private void EnterFly()
        {
            _mover.UseGravity = false;
            _flyElapsed = 0f;
            _mover.SetVelocity(Vector3.zero);
        }

        private void EnterCharge()
        {
            _chargeTimer = 0f;
            // The player can now sidestep. Do not sample their position again on launch.
            _targetPos = _detector.CurrentTarget.transform.position + _config.dashHeightOffset * Vector3.up;
            if (!_lockLine) _lockLine = CombatLine.Create(_entity.transform, new Color(1, .65f, .12f), .035f);
            _lockLine.enabled = true;
            CombatLine.Segment(_lockLine, _entity.transform.position, _targetPos);
        }

        private void EnterDash()
        {
            _barrier?.SetColliderEnable(false);
            _mover.UseGravity = false; // Disable gravity during dash

            _dashStartPos = _entity.transform.position;
            _dashDirection = _targetPos - _dashStartPos;
            _dashDirection.Normalize();
            // Face the dash direction
            if (_dashDirection.sqrMagnitude > 0.001f)
                _mover.SetRotation(Quaternion.LookRotation(_dashDirection));
        }

        private void EnterRebound()
        {
            _mover.UseGravity = true;
            var horizontalDir = Vector3.ProjectOnPlane(-_dashDirection, Vector3.up).normalized;
            // Face away from target (rebound direction)
            if (horizontalDir.sqrMagnitude > 0.001f)
                _mover.SetRotation(Quaternion.LookRotation(horizontalDir));
            var reboundDir = (horizontalDir + Vector3.up * _config.reboundUpwardRatio).normalized;
            _mover.SetVelocity(reboundDir * _config.reboundForce);
        }

        // ================================================================
        // STATE UPDATES
        // ================================================================

        private void WaitForOpening()
        {
            if (!_detector.InAttackRange)
            {
                TransitionTo(Phase.Idle);
                return;
            }

            if (!GroundDetection()) return;
            var target = _detector.CurrentTarget.GetComponent<BattleEntity>();
            if (TryReserve(target, _config.attackSpacing)) TransitionTo(Phase.Prepare);
        }

        internal static bool TryReserve(BattleEntity target, float delay)
        {
            if (!target.TryGet<AttackSpacing>(out var spacing))
            {
                spacing = new AttackSpacing();
                target.RegisterComponent(spacing);
            }
            if (spacing.Remaining > 0f) return false;
            spacing.Remaining = delay;
            return true;
        }

        private void UpdatePrepare(float deltaTime)
        {
            _prepareTimer += deltaTime;
            if (_prepareTimer < _config.preparationTime)
                return;

            // Always fly up before dashing — fast and consistent
            _targetFlyHeight = _detector.CurrentTarget.transform.position.y + _config.flyHeightOffset;
            TransitionTo(Phase.Fly);
        }

        private void UpdateFly(float deltaTime)
        {
            _flyElapsed += deltaTime;

            if (_flyElapsed >= FlyMaxTime || _entity.transform.position.y >= _targetFlyHeight)
            {
                TransitionTo(Phase.Charge);
                return;
            }

            float speed = Mathf.Lerp(0f, UppingSpeed, Mathf.Clamp01(_flyElapsed / _config.flyAccelTime));
            _mover.SetVelocity(speed * Vector3.up);
        }

        private void UpdateCharge(float deltaTime)
        {
            _chargeTimer += deltaTime;
            if (_chargeTimer < _config.chargingTime)
                return;

            TransitionTo(Phase.Dash);
            UpdateDash(deltaTime); // Sweep the very first step too.
        }

        private void UpdateDash(float deltaTime)
        {
            var bounds = _cachedCollider.bounds;
            float radius = bounds.extents.x;
            var origin = bounds.center;
            // The detector already resolved the player root from their child collider.
            // A sphere cast alone cannot see an overlap at the start of the step.
            if (Physics.CheckSphere(origin, radius, PlayerMask, QueryTriggerInteraction.Ignore))
            {
                OnHitTarget(_detector.CurrentTarget);
                return;
            }

            // Resolve the first contact only, so a wall can shield the player.
            var travelDist = _config.dashSpeed * deltaTime;
            if (Physics.SphereCast(origin, radius, _dashDirection, out var hit, travelDist,
                CollisionMask, QueryTriggerInteraction.Ignore))
            {
                if ((PlayerMask & (1 << hit.collider.gameObject.layer)) != 0)
                {
                    OnHitTarget(_detector.CurrentTarget);
                    return;
                }
                TransitionTo(Phase.Rebound);
                if (hit.normal.y < 0.7f)
                {
                    var bounceDir = Vector3.Reflect(_dashDirection, hit.normal);
                    _mover.SetVelocity(bounceDir * _config.dashSpeed * _config.wallBounceMultiplier);
                }
                return;
            }

            if (_dashDirection == Vector3.zero ||
                Vector3.Distance(_entity.transform.position, _dashStartPos) > MaxDashDistance ||
                GroundDetection(detectPlayer: false))
            {
                TransitionTo(Phase.Rebound);
                return;
            }

            _mover.SetVelocity(_config.dashSpeed * _dashDirection);
        }

        // ================================================================
        // HIT DETECTION
        // ================================================================

        private void OnHitTarget(GameObject target)
        {
            var damageInfo = DamageInfo.Create(
                target,
                _config.attackDamage,
                new List<string> { "dash" },
                _dashDirection,
                0,
                _entity.gameObject);

            SystemRepository.Instance.GetSystem<IDamageSystem>()?.ApplyDamage(damageInfo);
            Debug.Log($"[Dash] Damage applied to Player: {_config.attackDamage} dmg, target={target.name}");

            TransitionTo(Phase.Rebound);
        }

        // ================================================================
        // GROUND DETECTION
        // ================================================================

        private bool GroundDetection(bool detectPlayer = true)
        {
            int mask = detectPlayer ? CollisionMask : CollisionMask & ~PlayerMask;
            var bounds = _cachedCollider.bounds;
            return Physics.Raycast(bounds.center, Vector3.down, bounds.extents.y + 0.05f, mask,
                QueryTriggerInteraction.Ignore);
        }
    }
}
