using System;
using System.IO;
using System.Security.Cryptography;
using GenBall.BattleSystem.Weapons;
using GenBall.BattleSystem.Weapons.Accessory;
using NUnit.Framework;
using UnityEditor;

namespace GenBall.Map.Editor
{
    public class RelaySaveTests
    {
        private string _folder, _file;
        private RelaySaveStore _store;
        private EvolutionConfig _config;
        private const RelayWorld Station = RelayWorld.ClearedA | RelayWorld.StationUnlocked;
        private static readonly RelayCheckpoint Rifle = new(RelayRange.Station, Station | RelayWorld.StationData,
            30, 2, 3, GunModule.QuickReload | GunModule.Incendiary, new RelayGrowth(0, 30, 1, RelaySkill.None));

        [SetUp]
        public void Setup()
        {
            _config = AssetDatabase.LoadAssetAtPath<EvolutionConfig>(EvolutionSystem.ConfigPath);
            _folder = Path.Combine(Path.GetTempPath(), "RelayTest-" + Guid.NewGuid().ToString("N"));
            _file = Path.Combine(_folder, "checkpoint.sav");
            _store = new RelaySaveStore(_file, _config);
        }

        [TearDown]
        public void Cleanup()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [TestCase(0, 0, false, true)]
        [TestCase(1, 3, false, true)]
        [TestCase(1, 4, false, false)]
        [TestCase(1, 3, true, false)]
        [TestCase(2, 8, true, true)]
        [TestCase(2, 9, true, false)]
        [TestCase(3, 8, true, false)]
        public void SunriseChecksProgressAgainstConfiguredRooms(int completed, int kills, bool station, bool valid)
        {
            var route = RelayRoute.Sunrise;
            Assert.IsNotNull(route);
            Assert.IsNull(route.Validate());
            var store = new RelaySaveStore(_file, _config, route: route);
            var point = new RelayCheckpoint(station ? 1 : 0, station ? Station : 0, kills * 10,
                kills >= 8 ? 3 : 1, kills, GunModule.None,
                new RelayGrowth(0, kills * RelayGrowth.PerKill, 0, RelaySkill.None), route: route, completed: completed);
            Assert.AreEqual(valid, store.TrySave(point, out var error), error);
            if (!valid) return;
            Assert.IsFalse(_store.TryLoad(out _, out _));
            Assert.IsFalse(_store.TrySave(point, out _));
            Assert.IsFalse(store.TrySave(Rifle, out _));
            Assert.IsTrue(store.TryLoad(out var restored, out error), error);
            Assert.AreEqual(point, restored);
        }

        [Test]
        public void ChangedRouteRejectsOldProgressWithoutReplacingIt()
        {
            var route = UnityEngine.Object.Instantiate(RelayRoute.Sunrise);
            try
            {
                var store = new RelaySaveStore(_file, _config, route: route);
                Assert.IsTrue(store.TrySave(new RelayCheckpoint(0, 0, 0, 1, 0, GunModule.None, route: route), out var reason), reason);
                var bytes = File.ReadAllBytes(_file);
                route.revision++;
                Assert.IsFalse(store.TryLoad(out _, out var error));
                StringAssert.Contains("路线已更新", error);
                Assert.AreEqual(bytes, File.ReadAllBytes(_file));
            }
            finally { UnityEngine.Object.DestroyImmediate(route); }
        }

        [Test]
        public void FirstSaveThenReplaceAndReopen()
        {
            Assert.IsFalse(_store.TryLoad(out _, out var error));
            StringAssert.Contains("暂无", error);
            Assert.IsTrue(_store.TrySave(new RelayCheckpoint(0, 0, 0, 1, 0, GunModule.Overdrive), out error), error);
            Assert.IsTrue(_store.TrySave(Rifle, out error), error);
            Assert.IsTrue(new RelaySaveStore(_file, _config).TryLoad(out var saved, out error), error);
            Assert.AreEqual(Rifle, saved);
            Assert.AreEqual(1, Directory.GetFiles(_folder).Length);
        }

        [Test]
        public void ClearedWithoutCreditAtEntranceDoesNotRequireStationOrKills()
        {
            var entrance = new RelayCheckpoint(0, RelayWorld.ClearedA, 0, 1, 0, GunModule.None);
            Assert.IsTrue(_store.TrySave(entrance, out var error), error);
            Assert.IsTrue(_store.TryLoad(out var saved, out error), error);
            Assert.AreEqual(entrance, saved);
        }

        [Test]
        public void FailedReplacementPreservesOldBytesThenRetryWorks()
        {
            Assert.IsTrue(_store.TrySave(Rifle, out _));
            var before = File.ReadAllBytes(_file);
            var failing = new RelaySaveStore(_file, _config, (temp, dest) =>
            {
                Assert.IsTrue(File.Exists(temp));
                throw new IOException("simulated replace failure");
            });
            var next = new RelayCheckpoint(0, Station, 30, 1, 3, GunModule.ShieldAmp,
                new RelayGrowth(0, 30, 0, RelaySkill.None));
            Assert.IsFalse(failing.TrySave(next, out var error));
            StringAssert.Contains("重试", error);
            Assert.AreEqual(before, File.ReadAllBytes(_file));
            Assert.AreEqual(1, Directory.GetFiles(_folder).Length);
            Assert.IsTrue(_store.TrySave(next, out _));
            Assert.IsTrue(_store.TryLoad(out var result, out _));
            Assert.AreEqual(next, result);
        }

        [TestCase(1, 10)]
        [TestCase(2, 13)]
        public void LegacySlotConvertsOnceWithoutWritingUntilSave(int version, int words)
        {
            Assert.IsTrue(_store.TrySave(Rifle, out _));
            var legacy = File.ReadAllBytes(_file);
            int size = words * sizeof(int);
            Array.Resize(ref legacy, size + 32);
            BitConverter.GetBytes(version).CopyTo(legacy, sizeof(int));
            using var sha = SHA256.Create();
            sha.ComputeHash(legacy, 0, size).CopyTo(legacy, size);
            File.WriteAllBytes(_file, legacy);
            Assert.IsTrue(_store.TryLoad(out var point, out _));
            Assert.AreEqual(Rifle, point);
            Assert.AreEqual(legacy, File.ReadAllBytes(_file));
            Assert.IsTrue(_store.TrySave(point, out _));
            Assert.AreEqual(3, BitConverter.ToInt32(File.ReadAllBytes(_file), sizeof(int)));
            Assert.IsTrue(_store.TryLoad(out var reopened, out _));
            Assert.AreEqual(point, reopened);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void ShotgunPlanIsIndependentOfActiveStageAndUnavailableAssetsPreserveDisk(int level)
        {
            var point = new RelayCheckpoint(1, Rifle.World | RelayWorld.StationBlueprints, 30, level, 3,
                GunModule.Choke | GunModule.ShieldAmp, Rifle.Growth, WeaponId.Shotgun);
            Assert.IsTrue(_store.TrySave(point, out var error), error);
            Assert.IsTrue(_store.TryLoad(out var loaded, out error), error);
            Assert.AreEqual(point, loaded);
            var bytes = File.ReadAllBytes(_file);
            Assert.AreEqual((int)(level == 1 ? WeaponId.Pistol : WeaponId.Shotgun), BitConverter.ToInt32(bytes, 8 * sizeof(int)));
            var missing = new RelaySaveStore(_file, _config, available: id => id != WeaponId.Shotgun);
            Assert.IsFalse(missing.TryLoad(out _, out error));
            StringAssert.Contains("资源", error);
            Assert.AreEqual(bytes, File.ReadAllBytes(_file));
            Assert.IsTrue(missing.TrySave(Rifle, out _));
            Assert.IsFalse(missing.TrySave(point, out _));
            Assert.IsTrue(_store.TryLoad(out var previous, out _));
            Assert.AreEqual(Rifle, previous);
        }

        [TestCase(WeaponId.Shotgun, GunModule.None, false)]
        [TestCase(WeaponId.Shotgun, GunModule.Choke | GunModule.QuickReload, true)]
        [TestCase(WeaponId.Rifle, GunModule.Choke, true)]
        [TestCase(WeaponId.Pistol, GunModule.None, true)]
        public void InvalidPresetCannotReplaceSlot(WeaponId second, GunModule modules, bool unlocked)
        {
            Assert.IsTrue(_store.TrySave(Rifle, out _));
            var world = unlocked ? Rifle.World | RelayWorld.StationBlueprints : Rifle.World;
            var invalid = new RelayCheckpoint(1, world, 30, 1, 3, modules, Rifle.Growth, second);
            Assert.IsFalse(_store.TrySave(invalid, out _));
            Assert.IsTrue(_store.TryLoad(out var previous, out _));
            Assert.AreEqual(Rifle, previous);
        }

        [Test]
        public void SettlementAndPurchasesArePreviewsUntilCommitted()
        {
            var start = new RelayGrowth(3, 0, 0, RelaySkill.None);
            Assert.IsTrue(start.TrySettle(RelaySkill.None, out var settled, out _));
            Assert.AreEqual(new RelayGrowth(0, 30, 0, RelaySkill.None), settled);
            Assert.IsTrue(settled.TrySettle(RelaySkill.None, out var again, out _));
            Assert.AreEqual(settled, again);
            Assert.IsTrue(start.TrySettle(RelaySkill.Core, out var core, out _));
            Assert.AreEqual(3, start.Pending);
            Assert.AreEqual(20, core.Circular);
            Assert.IsTrue(core.TrySettle(RelaySkill.Barrier, out var barrier, out _));
            Assert.IsTrue(barrier.ValidSave(3, false));
            Assert.IsTrue(core.Collect().TrySettle(RelaySkill.Power, out var power, out _));
            Assert.IsTrue(power.ValidSave(3, true));
            Assert.AreEqual(0, power.Lost);
            Assert.IsFalse(power.CreditKill().ValidSave(4, true));
        }

        [TestCase(0, 0, RelaySkill.None, RelaySkill.Core, "圆形")]
        [TestCase(30, 1, RelaySkill.None, RelaySkill.Power, "先解锁")]
        [TestCase(20, 0, RelaySkill.Core, RelaySkill.Core, "已解锁")]
        [TestCase(20, 0, RelaySkill.Core, RelaySkill.Power, "失落")]
        [TestCase(30, 1, RelaySkill.None, RelaySkill.Core | RelaySkill.Power, "无效")]
        [TestCase(30, 1, RelaySkill.None, (RelaySkill)8, "无效")]
        public void RejectedPurchaseDoesNotSpend(int circular, int lost, RelaySkill owned, RelaySkill purchase, string reason)
        {
            var before = new RelayGrowth(0, circular, lost, owned);
            Assert.IsFalse(before.TrySettle(purchase, out var after, out var error));
            StringAssert.Contains(reason, error);
            Assert.AreEqual(before, after);
        }

        [TestCase(10, 1, RelaySkill.Barrier)] // correct price but no core
        [TestCase(0, 1, RelaySkill.Core | RelaySkill.Power)] // spent pickup refunded
        [TestCase(-20, 0, RelaySkill.Core | RelaySkill.Barrier | RelaySkill.Power)]
        [TestCase(30, 1, (RelaySkill)8)]
        public void InvalidSkillStateCannotReplaceSlot(int circular, int lost, RelaySkill skills)
        {
            Assert.IsTrue(_store.TrySave(Rifle, out _));
            var invalid = new RelayCheckpoint(1, Rifle.World, 30, 2, 3, Rifle.Modules, new RelayGrowth(0, circular, lost, skills));
            Assert.IsFalse(_store.TrySave(invalid, out _));
            Assert.IsTrue(_store.TryLoad(out var saved, out _));
            Assert.AreEqual(Rifle, saved);
        }

        [TestCase(1, 1)]    // legacy header on a longer payload
        [TestCase(1, 2)]    // V2 header on a longer payload
        [TestCase(1, 4)]    // version
        [TestCase(13, 3)]   // locked shotgun
        [TestCase(13, 2)]   // cannon cannot replace rifle
        [TestCase(10, 31)]  // extra circular data
        [TestCase(11, 2)]   // duplicate pickup
        [TestCase(12, 8)]   // unknown skill
        [TestCase(2, 5)]    // anchor
        [TestCase(3, 5)]    // item without station
        [TestCase(3, 6)]    // station without cleared A
        [TestCase(3, 31)]   // unknown world fact
        [TestCase(4, 29)]   // points
        [TestCase(5, 3)]    // locked gun
        [TestCase(5, -1)]
        [TestCase(6, 4)]
        [TestCase(7, 16)]   // locked choke
        [TestCase(7, 32)]   // unknown module
        [TestCase(7, 6)]    // overload
        [TestCase(8, 0)]    // mismatched primary
        [TestCase(9, 1)]    // unknown ability
        public void InvalidFieldsRejectedEvenWithMatchingDigest(int field, int value)
        {
            Assert.IsTrue(_store.TrySave(Rifle, out _));
            var bytes = File.ReadAllBytes(_file);
            BitConverter.GetBytes(value).CopyTo(bytes, field * sizeof(int));
            int size = bytes.Length - 32;
            using var sha = SHA256.Create();
            sha.ComputeHash(bytes, 0, size).CopyTo(bytes, size);
            File.WriteAllBytes(_file, bytes);
            Assert.IsFalse(_store.TryLoad(out var point, out var error));
            Assert.IsNotEmpty(error);
            Assert.AreEqual(default(RelayCheckpoint), point);
            Assert.AreEqual(bytes, File.ReadAllBytes(_file));
        }

        [Test]
        public void CorruptionTruncationAndBadSelectionNeverReplaceProgress()
        {
            Assert.IsTrue(_store.TrySave(Rifle, out _));
            Assert.IsFalse(_store.TrySave(new RelayCheckpoint(0, 0, 0, 1, 0, (GunModule)99), out _));
            Assert.IsTrue(_store.TryLoad(out var saved, out _));
            Assert.AreEqual(Rifle, saved);
            var bytes = File.ReadAllBytes(_file);
            bytes[28] ^= 1;
            File.WriteAllBytes(_file, bytes);
            Assert.IsFalse(_store.TryLoad(out _, out _));
            File.WriteAllBytes(_file, new byte[3]);
            Assert.IsFalse(_store.TryLoad(out _, out _));
        }
    }
}
