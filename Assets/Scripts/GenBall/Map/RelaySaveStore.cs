using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using GenBall.BattleSystem.Weapons;
using GenBall.BattleSystem.Weapons.Factory;
using GenBall.BattleSystem.Weapons.Accessory;
using UnityEngine;
using Yueyn.Main;

namespace GenBall.Map
{
    // One independent Windows slot. Never import or write the campaign providers.
    public sealed class RelaySaveStore
    {
        private const int Magic = 0x594C4552; // RELY
        private const int Version = 3;
        private const int LegacySize = 10 * sizeof(int);
        private const int GrowthSize = LegacySize + 3 * sizeof(int);
        private const int PayloadSize = GrowthSize + sizeof(int);
        private const int DigestSize = 32;
        private readonly string _path;
        private readonly EvolutionConfig _config;
        private readonly Func<WeaponId, bool> _available;
        private readonly Action<string, string> _replace;

        private readonly RelayRoute _route;
        private string Title => _route ? _route.title : "演练";
        private const int RouteSize = PayloadSize + 2 * sizeof(int);
        private const int RouteMagic = 0x52544531;

        public static RelaySaveStore Current => For(null);

        public static RelaySaveStore For(RelayRoute route)
        {
#if GENBALL_RELAY_SMOKE
            var root = Path.Combine(Application.dataPath, "..", "SmokeData");
#else
            var root = Application.persistentDataPath;
#endif
            return new RelaySaveStore(Path.Combine(root, route ? route.name : "RelayRange", "checkpoint.sav"),
                SystemRepository.Instance.GetSystem<IEvolutionSystem>().Config,
                available: WeaponEntityFactory.Available, route: route);
        }

        public RelaySaveStore(string path, EvolutionConfig config, Action<string, string> replace = null,
            Func<WeaponId, bool> available = null, RelayRoute route = null)
        {
            _path = path;
            _route = route;
            _config = config;
            _available = available;
            _replace = replace ?? ((source, target) => File.Replace(source, target, null));
        }

        private bool Valid(RelayCheckpoint point, EvolutionStageConfig stage)
        {
            const RelayWorld known = RelayWorld.ClearedA | RelayWorld.StationUnlocked | RelayWorld.StationData | RelayWorld.StationBlueprints;
            bool unlocked = point.Has(RelayWorld.StationUnlocked);
            if ((point.World & ~known) != 0 || (!point.AtStation && point.Anchor != RelayRange.Entrance) ||
                (!unlocked && (point.AtStation || point.Has(RelayWorld.StationData | RelayWorld.StationBlueprints)))) return false;
            if (point.Route != _route) return false;
            bool cleared = point.Has(RelayWorld.ClearedA);
            if (!cleared && unlocked) return false;
            int limit = cleared ? 3 : 0;
            if (_route)
            {
                if (_route.Validate() != null || point.Completed < 0 || point.Completed > _route.approach.Length ||
                    cleared != (point.Completed == _route.approach.Length)) return false;
                limit = _route.KillLimit(point.Completed);
            }
            else if (point.Completed != 0) return false;
            return point.Kills >= 0 && point.Kills <= limit && point.Points == 10 * point.Kills &&
                point.Level >= 1 && stage != null && point.Points >= stage.needKillPoints &&
                LoadoutCatalog.Rejection(point.Modules, point.SecondWeapon, point.Has(RelayWorld.StationBlueprints)) == null &&
                (unlocked || point.Growth.Skills == RelaySkill.None) &&
                point.Growth.ValidSave(point.Kills, point.Has(RelayWorld.StationData));
        }

        private bool ResourcesReady(RelayCheckpoint point, EvolutionStageConfig stage)
        {
            return _config.Resolve(2, point.SecondWeapon)?.weaponId == point.SecondWeapon &&
                (_available == null || (_available(stage.weaponId) &&
                    (stage.weaponId == point.SecondWeapon || _available(point.SecondWeapon))));
        }

        public bool TrySave(RelayCheckpoint point, out string error)
        {
            error = "当前进度或配装无效，未保存";
            var stage = _config?.Resolve(point.Level, point.SecondWeapon);
            if (!Valid(point, stage)) return false;
            error = "枪械资源缺失，原存档未变";
            if (!ResourcesReady(point, stage)) return false;

            var temp = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                using var buffer = new MemoryStream();
                using var writer = new BinaryWriter(buffer);
                writer.Write(_route ? RouteMagic : Magic);
                writer.Write(Version);
                writer.Write(point.Anchor);
                writer.Write((int)point.World);
                writer.Write(point.Points);
                writer.Write(point.Level);
                writer.Write(point.Kills);
                writer.Write((int)point.Modules);
                writer.Write((int)stage.weaponId);
                writer.Write((int)LoadoutCatalog.StackGun.Id);
                writer.Write(point.Growth.Circular);
                writer.Write(point.Growth.Lost);
                writer.Write((int)point.Growth.Skills);
                writer.Write((int)point.SecondWeapon);
                if (_route)
                {
                    writer.Write(_route.revision);
                    writer.Write(point.Completed);
                }
                var payload = buffer.ToArray();
                using var sha = SHA256.Create();
                var digest = sha.ComputeHash(payload);
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    file.Write(payload, 0, payload.Length);
                    file.Write(digest, 0, digest.Length);
                    file.Flush(true);
                }
                // Never delete or truncate the last good file to make room for a replacement.
                if (File.Exists(_path)) _replace(temp, _path);
                else File.Move(temp, _path);
                error = null;
                return true;
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                Debug.LogWarning($"[Relay] Save failed: {ex.Message}");
                error = "保存失败，原存档未变，请重试";
                return false;
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (Exception ex) when (IsFileError(ex)) { Debug.LogWarning(ex.Message); }
            }
        }

        public bool TryLoad(out RelayCheckpoint point, out string error)
        {
            point = default;
            error = $"{Title}存档损坏";
            try
            {
                using var file = File.OpenRead(_path);
                if (_route ? file.Length != RouteSize + DigestSize :
                    file.Length != PayloadSize + DigestSize && file.Length != GrowthSize + DigestSize &&
                    file.Length != LegacySize + DigestSize) return false;
                using var reader = new BinaryReader(file);
                var payload = reader.ReadBytes((int)file.Length - DigestSize);
                using var sha = SHA256.Create();
                if (!sha.ComputeHash(payload).SequenceEqual(reader.ReadBytes(DigestSize))) return false;
                using var data = new BinaryReader(new MemoryStream(payload));
                if (data.ReadInt32() != (_route ? RouteMagic : Magic)) return false;
                int version = data.ReadInt32();
                if (_route ? version != Version :
                    (version != Version || payload.Length != PayloadSize) &&
                    (version != 2 || payload.Length != GrowthSize) &&
                    (version != 1 || payload.Length != LegacySize))
                {
                    error = $"{Title}存档版本不兼容";
                    return false;
                }
                int anchor = data.ReadInt32();
                var world = (RelayWorld)data.ReadInt32();
                int points = data.ReadInt32(), level = data.ReadInt32(), kills = data.ReadInt32();
                var modules = (GunModule)data.ReadInt32();
                int primary = data.ReadInt32(), ability = data.ReadInt32();
                // V1 had no purchases. Derive balances without writing during title/continue.
                var growth = version == 1
                    ? new RelayGrowth(0, kills * RelayGrowth.PerKill, (world & RelayWorld.StationData) != 0 ? 1 : 0, RelaySkill.None)
                    : new RelayGrowth(0, data.ReadInt32(), data.ReadInt32(), (RelaySkill)data.ReadInt32());
                if (version < 3 && (world & RelayWorld.StationBlueprints) != 0) return false;
                var second = version < 3 ? WeaponId.Rifle : (WeaponId)data.ReadInt32();
                if (_route && data.ReadInt32() != _route.revision)
                {
                    error = $"{Title}路线已更新，请重新开始";
                    return false;
                }
                var saved = new RelayCheckpoint(anchor, world, points, level, kills, modules, growth, second,
                    _route, _route ? data.ReadInt32() : 0);
                var stage = _config?.Resolve(saved.Level, second);
                if (!Valid(saved, stage) || primary != (int)stage.weaponId || ability != (int)LoadoutCatalog.StackGun.Id)
                {
                    error = $"{Title}进度或配装无效";
                    return false;
                }
                if (!ResourcesReady(saved, stage))
                {
                    error = "枪械资源缺失，原存档未变";
                    return false;
                }
                point = saved;
                error = null;
                return true;
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                error = ex is FileNotFoundException || ex is DirectoryNotFoundException
                    ? $"暂无{Title}存档" : $"{Title}存档读取失败";
                return false;
            }
        }

        private static bool IsFileError(Exception ex) => ex is IOException || ex is UnauthorizedAccessException ||
            ex is NotSupportedException || ex is System.Security.SecurityException;
    }
}
