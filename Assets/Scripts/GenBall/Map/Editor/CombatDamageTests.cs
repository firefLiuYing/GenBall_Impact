using GenBall.BattleSystem;
using GenBall.BattleSystem.Bullets;
using GenBall.BattleSystem.Framework;
using GenBall.Framework.Entity;
using GenBall.Procedure.Game;
using NUnit.Framework;
using UnityEngine;
using Yueyn.Main;

namespace GenBall.Map.Editor
{
    public class CombatDamageTests
    {
        private GameObject _room;
        private BattleEntity _owner, _direct, _nearby;
        private BulletInstance _bullet;
        private HitResult Hit => new()
        {
            Target = _direct.transform.GetChild(0).gameObject,
            Point = _direct.transform.position
        };

        private BattleEntity Actor(float offset)
        {
            var go = new GameObject("Damage test");
            go.transform.SetParent(_room.transform, false);
            go.transform.localPosition = Vector3.right * offset;
            var entity = go.AddComponent<BattleEntity>();
            var stats = new StatComponent();
            stats.SetBase("MaxHealth", 100);
            entity.RegisterComponent(stats);
            entity.RegisterComponent(new EventDispatcherComponent(entity));
            var receiver = new DamageReceiverComponent(entity);
            entity.RegisterComponent(receiver);
            entity.RegisterComponentAs<IDamageable>(receiver);
            entity.RegisterComponent(new BurnEffect(entity));
            for (int i = 0; i < 2; i++)
                new GameObject("Hurtbox", typeof(SphereCollider)).transform.SetParent(go.transform, false);
            return entity;
        }

        [SetUp]
        public void Setup()
        {
            var systems = SystemRepository.Instance;
            systems.RegisterSystem<IDamageSystem>(new DamageSystemDefault());
            systems.RegisterSystem<IPauseSystem>(new BattleSystem.Framework.Tests.MockPauseSystem());
            systems.RegisterSystem<IEntityUpdateSystem>(new EntityUpdateSystem());
            _room = new GameObject("Combat test");
            _room.transform.position = Vector3.up * 1000;
            _owner = Actor(-2);
            _direct = Actor(0);
            _nearby = Actor(2);
            Physics.SyncTransforms();
            _bullet = new BulletInstance();
            Fire(true);
        }

        private void Fire(bool ignite) => _bullet.Init(new BulletFireParams
        {
            Source = _owner.gameObject, FinalDamage = 30, Incendiary = ignite
        }, new(), null, null);

        [TearDown]
        public void Cleanup()
        {
            _bullet?.Recycle();
            Object.DestroyImmediate(_room);
            SystemRepository.Instance.UnregisterSystem<IEntityUpdateSystem>();
            SystemRepository.Instance.UnregisterSystem<IPauseSystem>();
            SystemRepository.Instance.UnregisterSystem<IDamageSystem>();
        }

        [Test]
        public void DirectPenetrationAndSplashShareOneHitPerActor()
        {
            new PenetrateBehavior(2).OnHit(_bullet, Hit);
            new AOEDamageBehavior(3, 15, -1).OnHit(_bullet, Hit);
            Assert.AreEqual(100, _owner.Get<DamageReceiverComponent>().Health);
            Assert.AreEqual(70, _direct.Get<DamageReceiverComponent>().Health);
            Assert.AreEqual(85, _nearby.Get<DamageReceiverComponent>().Health);
            Assert.AreEqual(5, _direct.Get<BurnEffect>().Remaining);
            Assert.AreEqual(0, _nearby.Get<BurnEffect>().Remaining);
        }

        [Test]
        public void BlockedHitDoesNotIgniteAndPoolReuseStartsClean()
        {
            var hp = _direct.Get<DamageReceiverComponent>();
            hp.IsInvincible = true;
            new DealDamageBehavior().OnHit(_bullet, Hit);
            Assert.AreEqual(0, _direct.Get<BurnEffect>().Remaining);
            hp.IsInvincible = false;
            _bullet.Recycle();
            Fire(false);
            new DealDamageBehavior().OnHit(_bullet, Hit);
            Assert.AreEqual(70, hp.Health);
            Assert.AreEqual(0, _direct.Get<BurnEffect>().Remaining);
        }

        [Test]
        public void RefreshKeepsCadenceAndCaptureFreezesBurnWithoutStunning()
        {
            var events = _direct.Get<EventDispatcherComponent>();
            var dispatcher = new CommandDispatcherComponent();
            var reaction = new HitReactionComponent(dispatcher, events);
            var burn = _direct.Get<BurnEffect>();
            int ticks = 0;
            events.Subscribe<HealthChangedEventData>((int)EntityEventId.HealthChanged, data =>
            {
                Assert.AreSame(_owner.gameObject, data.DamageSource);
                Assert.IsTrue(data.IsPeriodic);
                ticks++;
            });
            burn.Ignite(_owner.gameObject);
            burn.LogicUpdate(.3f);
            burn.Ignite(_owner.gameObject);
            _direct.gameObject.SetActive(false);
            burn.LogicUpdate(4);
            Assert.AreEqual(0, ticks);
            _direct.gameObject.SetActive(true);
            burn.LogicUpdate(.11f);
            Assert.AreEqual(1, ticks);
            burn.LogicUpdate(3);
            Assert.AreEqual(5, ticks);
            Assert.AreEqual(50, _direct.Get<DamageReceiverComponent>().Health);
            Assert.IsFalse(reaction.IsStunned);
        }
    }
}
