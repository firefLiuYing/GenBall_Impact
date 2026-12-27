using GenBall.BattleSystem.Command;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Mover;
using GenBall.Enemy;
using GenBall.Enemy.Detect;
using GenBall.Framework.Entity;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Yueyn.Main;
using Phase = GenBall.BattleSystem.Executors.EnemyDashExecutor.Phase;

namespace GenBall.BattleSystem.Executors.Tests
{
    public class EnemyDashExecutorTests
    {
        private const float Step = .02f;
        private GameObject _floor;
        private Transform _player;
        private StatComponent _stats;
        private EnemyConfigSo _config;
        private EntityUpdateSystem _updates;
        private RigidbodyMover _mover;
        private EnemyDashExecutor _attack;

        [SetUp]
        public void SetUp()
        {
            _updates = new EntityUpdateSystem();
            SystemRepository.Instance.RegisterSystem<IEntityUpdateSystem>(_updates);
            SystemRepository.Instance.RegisterSystem<IDamageSystem>(new DamageSystemDefault());
            _config = AssetDatabase.LoadAssetAtPath<EnemyConfigSo>(
                "Assets/AssetBundles/Common/Orbis/NormalOrbis/Prefab/Test Enemy Config So.asset");

            _floor = new GameObject("Dash test");
            _floor.transform.position = new Vector3(123f, 80f, 123f);
            var ground = _floor.AddComponent<BoxCollider>();
            ground.center = Vector3.down * .5f;
            ground.size = new Vector3(30f, 1f, 30f);

            _player = Child("Player", new Vector3(0f, 1f, 1.5f));
            var player = _player.gameObject.AddComponent<BattleEntity>();
            var model = new GameObject("Model");
            model.transform.SetParent(_player, false);
            model.layer = LayerMask.NameToLayer("Player");
            model.AddComponent<CapsuleCollider>().height = 2f;
            _stats = new StatComponent(player);
            _stats.SetBase("MaxHealth", 100);
            _stats.SetBase("Shield", 50);
            player.RegisterComponent(_stats);
            player.RegisterComponent<IDamageable>(new DamageReceiverComponent(player));
            _attack = CreateBall(0f, out _mover);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_floor);
            SystemRepository.Instance.UnregisterSystem<IDamageSystem>();
            SystemRepository.Instance.UnregisterSystem<IEntityUpdateSystem>();
        }

        private Transform Child(string name, Vector3 offset)
        {
            var child = new GameObject(name).transform;
            child.SetParent(_floor.transform, false);
            child.localPosition = offset;
            return child;
        }

        private EnemyDashExecutor CreateBall(float x, out RigidbodyMover mover)
        {
            var ball = Child("Ball", new Vector3(x, .5f, 0f)).gameObject;
            ball.layer = LayerMask.NameToLayer("Orbis");
            ball.AddComponent<SphereCollider>();
            mover = ball.AddComponent<RigidbodyMover>();
            var entity = ball.AddComponent<BattleEntity>();
            var detector = new EnemyDetector(ball.transform, LayerMask.GetMask("Player"),
                _config.detectRange, _config.hateRange, _config.attackRange);
            Physics.SyncTransforms();
            detector.LogicUpdate(Step);
            Assert.That(detector.CurrentTarget, Is.EqualTo(_player.gameObject));
            return new EnemyDashExecutor(mover, entity, _config, detector, null, null);
        }

        // Advance the ball manually between real physics queries in EditMode.
        private void AdvanceTo(Phase phase)
        {
            for (int tick = 0; tick < 100 && _attack.CurrentPhase != phase; ++tick)
            {
                _mover.transform.position += _mover.Velocity * Step;
                Physics.SyncTransforms();
                _attack.LogicUpdate(Step);
            }
            Assert.That(_attack.CurrentPhase, Is.EqualTo(phase));
        }

        [Test]
        public void StationaryPlayer_TakesOneShieldHitThroughChildCollider()
        {
            _attack.Attack(new AttackCommand(0));
            AdvanceTo(Phase.Rebound);
            _attack.LogicUpdate(Step);
            Assert.That(_stats.GetValue("Shield"), Is.EqualTo(50 - _config.attackDamage));
            Assert.That(_stats.GetValue("CurrentHealth"), Is.EqualTo(100));
        }

        [Test]
        public void SidestepAfterLock_MissesAndLeavesBallOpenAfterLanding()
        {
            _attack.Attack(new AttackCommand(0));
            AdvanceTo(Phase.Charge);
            _player.position += Vector3.right * 1.2f;
            AdvanceTo(Phase.Dash);
            Assert.That(_mover.Velocity.x, Is.Zero.Within(.001f));
            AdvanceTo(Phase.Rebound);
            Assert.That(_stats.GetValue("Shield"), Is.EqualTo(50));

            _mover.transform.localPosition = Vector3.up * .5f;
            _mover.SetVelocity(Vector3.zero);
            AdvanceTo(Phase.Recover);
            _attack.LogicUpdate(_config.landingRecovery - Step);
            _attack.Attack(new AttackCommand(0));
            Assert.That(_attack.CurrentPhase, Is.EqualTo(Phase.Recover));
            _attack.LogicUpdate(.03f);
            Assert.That(_attack.IsAttacking, Is.False);
        }

        [Test]
        public void TwoBalls_TargetingSamePlayer_StaggerWarnings()
        {
            var second = CreateBall(1.1f, out _);
            _attack.Attack(new AttackCommand(0));
            second.Attack(new AttackCommand(0));
            _attack.LogicUpdate(Step);
            second.LogicUpdate(Step);
            Assert.That(_attack.CurrentPhase, Is.EqualTo(Phase.Prepare));
            Assert.That(second.CurrentPhase, Is.EqualTo(Phase.Waiting));
            _updates.LogicUpdate(_config.attackSpacing);
            second.LogicUpdate(Step);
            Assert.That(second.CurrentPhase, Is.EqualTo(Phase.Prepare));
        }

        [Test]
        public void DisabledDuringLogicSnapshot_CannotLandAnotherHit()
        {
            _attack.Attack(new AttackCommand(0));
            AdvanceTo(Phase.Dash);
            _mover.gameObject.SetActive(false);
            _player.position = _mover.transform.position;
            Physics.SyncTransforms();
            _attack.LogicUpdate(Step);
            Assert.That(_attack.IsAttacking, Is.False);
            Assert.That(_mover.UseGravity, Is.True);
            Assert.That(_stats.GetValue("Shield"), Is.EqualTo(50));
        }

        [TestCase(Phase.Prepare)]
        [TestCase(Phase.Fly)]
        [TestCase(Phase.Charge)]
        [TestCase(Phase.Dash)]
        public void Stun_StopsAttackRestoresGravityAndDropsQueuedJump(Phase phase)
        {
            var dispatcher = new CommandDispatcherComponent();
            var jump = new EnemyJumpMoveExecutor(_mover, _config, new MockCharacterGroundDetect(), null);
            dispatcher.RegisterExecutor<MoveCommand>(jump);
            dispatcher.RegisterExecutor<AttackCommand>(_attack);
            var events = new EventDispatcherComponent(_mover.GetComponent<BattleEntity>());
            _ = new HitReactionComponent(dispatcher, events);
            dispatcher.Issue(new MoveCommand(Vector3.right));
            dispatcher.Issue(new AttackCommand(0));
            Assert.That(jump.Velocity, Is.EqualTo(Vector3.zero));
            AdvanceTo(phase);
            events.FireNow((int)EntityEventId.HealthChanged,
                new HealthChangedEventData { OldHealth = 100, NewHealth = 0 });
            Assert.That(_attack.IsAttacking, Is.False);
            Assert.That(_mover.UseGravity, Is.True);
            Assert.That(_mover.Velocity, Is.EqualTo(Vector3.zero));
        }
    }
}
