using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Weapons;
using GenBall.BattleSystem.Weapons.Accessory;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Yueyn.Editor;

namespace GenBall.Map.Editor
{
    public class WeaponLoadoutTests
    {
        private StatComponent _player, _weapon;
        private WeaponLoadout _kit;

        private static StatComponent Gun()
        {
            var gun = new StatComponent();
            gun.SetBase("Damage", 20);
            gun.SetBase("ReloadTime", 2);
            gun.SetBase("FireInterval", 1);
            return gun;
        }

        [SetUp]
        public void Setup()
        {
            _player = new StatComponent();
            _player.SetBase("Shield", 100);
            _player.SetBase("MaxShield", 100);
            _kit = new WeaponLoadout(_player);
            _weapon = Gun();
            _kit.Bind(_weapon);
        }

        [Test]
        public void CatalogRejectsDuplicateUnknownAndMissingEntries()
        {
            var specs = new System.Collections.Generic.List<ModuleSpec>(LoadoutCatalog.Modules);
            Assert.IsNull(LoadoutCatalog.Validate(specs));
            specs.Add(specs[0]);
            Assert.IsNotNull(LoadoutCatalog.Validate(specs));
            specs[0] = new ModuleSpec((GunModule)32, "unknown", 1, "test");
            Assert.IsNotNull(LoadoutCatalog.Validate(specs));
            specs.RemoveRange(0, 2);
            Assert.IsNotNull(LoadoutCatalog.Validate(specs));
        }

        [Test]
        public void ShippedGearRequiresRealResourcesAndUniqueGuns()
        {
            var config = Object.Instantiate(AssetDatabase.LoadAssetAtPath<EvolutionConfig>(EvolutionSystem.ConfigPath));
            try
            {
                Assert.IsNull(AssetBundleBuilder.ValidateLoadout(config, AssetDatabase.LoadAssetAtPath<GameObject>));
                Assert.IsNotNull(AssetBundleBuilder.ValidateLoadout(config, _ => null));
                StringAssert.Contains("Shotgun.prefab", AssetBundleBuilder.ValidateLoadout(config,
                    path => path.EndsWith("Shotgun.prefab") ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path)));
                config.shotgun.needKillPoints++;
                Assert.IsNotNull(AssetBundleBuilder.ValidateLoadout(config, AssetDatabase.LoadAssetAtPath<GameObject>));
                config.shotgun.needKillPoints--;
                config.stageConfigs[1].weaponId = config.stageConfigs[0].weaponId;
                Assert.IsNotNull(AssetBundleBuilder.ValidateLoadout(config, AssetDatabase.LoadAssetAtPath<GameObject>));
            }
            finally { Object.DestroyImmediate(config); }
        }

        [Test]
        public void UtilityConflictBelowBudgetLeavesOriginalEffectsUntilValidRefit()
        {
            var original = GunModule.ShieldAmp | GunModule.QuickReload;
            Assert.IsTrue(_kit.Apply(original));
            var conflict = GunModule.Choke | GunModule.QuickReload;
            Assert.Less(WeaponLoadout.Cost(conflict), WeaponLoadout.Budget);
            StringAssert.Contains("槽位冲突", LoadoutCatalog.Rejection(conflict, WeaponId.Shotgun, true));
            Assert.IsFalse(_kit.Apply(conflict, WeaponId.Shotgun, true));
            Assert.IsFalse(_kit.Apply(GunModule.Choke, WeaponId.Shotgun, false));
            Assert.IsFalse(_kit.Apply(GunModule.Choke, WeaponId.Rifle, true));
            Assert.AreEqual(original, _kit.Modules);
            Assert.AreEqual(1.4f, _weapon.GetValue("ReloadTime"), .001);
            _kit.SetDamageBonus(40);
            Assert.IsTrue(_kit.Apply(GunModule.ShieldAmp | GunModule.Choke, WeaponId.Shotgun, true));
            Assert.AreEqual(2, _weapon.GetValue("ReloadTime"));
            Assert.AreEqual(42, (int)_weapon.GetValue("Damage"));
        }

        [Test]
        public void DamageSkillSurvivesModuleSwapsAndEvolutionWithoutStacking()
        {
            _kit.Bind(_weapon);
            _kit.SetDamageBonus(40);
            _kit.SetDamageBonus(40);
            Assert.AreEqual(28, _weapon.GetValue("Damage"), .001);
            _kit.Apply(GunModule.ShieldAmp);
            Assert.AreEqual(42, _weapon.GetValue("Damage"), .001);
            _weapon.SetBase("Damage", 50);
            Assert.AreEqual(105, (int)_weapon.GetValue("Damage"));
            var rifle = Gun();
            _kit.Bind(rifle);
            Assert.AreEqual(50, _weapon.GetValue("Damage"));
            Assert.AreEqual(42, rifle.GetValue("Damage"), .001);
            _kit.Apply(GunModule.None);
            Assert.AreEqual(28, rifle.GetValue("Damage"), .001);
        }

        [Test]
        public void InvalidOrOverBudgetPreservesInstalledEffects()
        {
            var original = GunModule.QuickReload | GunModule.ShieldAmp;
            Assert.IsTrue(_kit.Apply(original));
            Assert.IsFalse(_kit.Apply(GunModule.Overdrive | GunModule.ShieldAmp));
            Assert.IsFalse(_kit.Apply((GunModule)32));
            Assert.IsFalse(_kit.Apply(GunModule.Incendiary | GunModule.ShieldAmp));
            Assert.AreEqual(original, _kit.Modules);
            Assert.AreEqual(30, _weapon.GetValue("Damage"));
            Assert.AreEqual(1.4f, _weapon.GetValue("ReloadTime"), .001);
        }

        [Test]
        public void RemovalLeavesOtherSourcesIntact()
        {
            _weapon.AddModifier("Damage", new StatModifier(ModifierType.FlatAdd, 4));
            _kit.Apply(GunModule.ShieldAmp);
            _kit.Apply(GunModule.ShieldAmp);
            Assert.AreEqual(36, _weapon.GetValue("Damage"));
            _player.SetBase("Shield", 99);
            _kit.RefreshShield();
            Assert.AreEqual(24, _weapon.GetValue("Damage"));
            _player.SetBase("Shield", 100);
            _kit.RefreshShield();
            Assert.AreEqual(36, _weapon.GetValue("Damage"));
            _kit.Apply(GunModule.None);
            Assert.AreEqual(24, _weapon.GetValue("Damage"));
        }

        [Test]
        public void StreakRefreshesAtCapTransfersOnceAndExpires()
        {
            _kit.Apply(GunModule.Overdrive | GunModule.QuickReload);
            for (int i = 0; i < 3; i++) _kit.OnKill();
            _kit.LogicUpdate(4);
            _kit.OnKill();
            _kit.LogicUpdate(2);
            Assert.AreEqual(3, _kit.Stacks);
            var next = Gun();
            _kit.Bind(next);
            _kit.Bind(next);
            Assert.AreEqual(1, _weapon.GetValue("FireInterval"));
            Assert.AreEqual(2, _weapon.GetValue("ReloadTime"));
            Assert.AreEqual(1 / 1.3f, next.GetValue("FireInterval"), .001);
            Assert.AreEqual(1.4f, next.GetValue("ReloadTime"), .001);
            _kit.LogicUpdate(3);
            Assert.AreEqual(0, _kit.Stacks);
            Assert.AreEqual(1, next.GetValue("FireInterval"));
        }

        [Test]
        public void ReplacingModuleDropsStreak()
        {
            _kit.Apply(GunModule.Overdrive);
            _kit.OnKill();
            _kit.Apply(GunModule.ShieldAmp);
            Assert.AreEqual(0, _kit.Stacks);
            Assert.AreEqual(1, _weapon.GetValue("FireInterval"));
            Assert.AreEqual(30, _weapon.GetValue("Damage"));
        }
    }
}
