using GenBall.CombatState;
using GenBall.Enemy;
using GenBall.UI;
using GenBall.BattleSystem;
using System.Collections.Generic;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Executors;
using GenBall.BattleSystem.Weapons;
using GenBall.BattleSystem.Weapons.Factory;
using GenBall.BattleSystem.Weapons.Components.Ammo;
using GenBall.BattleSystem.Weapons.Accessory;
using GenBall.Event;
using GenBall.Event.Params;
using GenBall.Procedure.Execute;
using GenBall.Procedure.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using Yueyn.Event;
using Yueyn.Main;
using Yueyn.Resource;

namespace GenBall.Map
{
    // Permanent facts for this route. The gate follows A, independently of spawn location.
    [System.Flags]
    public enum RelayWorld { None = 0, ClearedA = 1, StationUnlocked = 2, StationData = 4, StationBlueprints = 8 }

    public readonly struct RelayCheckpoint
    {
        public readonly int Points;
        public readonly int Level;
        public readonly int Kills;
        public readonly GunModule Modules;
        public readonly WeaponId SecondWeapon;
        public readonly int Anchor;
        public readonly RelayWorld World;
        public readonly RelayGrowth Growth;
        public readonly RelayRoute Route;
        public readonly int Completed;

        public static RelayCheckpoint Start(RelayRoute route) =>
            new(RelayRange.Entrance, 0, 0, 0, 0, GunModule.None, route: route);
        public bool AtStation => Anchor == RelayRange.Station;
        public bool Has(RelayWorld fact) => (World & fact) != 0;

        public RelayCheckpoint(int anchor, RelayWorld world, int points, int level, int kills, GunModule modules,
            RelayGrowth growth = default, WeaponId secondWeapon = WeaponId.Rifle,
            RelayRoute route = null, int completed = 0)
        {
            Route = route;
            Completed = completed;
            Anchor = anchor;
            World = world;
            Points = points;
            Level = level;
            Kills = kills;
            Modules = modules;
            SecondWeapon = secondWeapon;
            Growth = growth;
        }

        public void Restore(IEvolutionSystem evolution)
        {
            evolution.ResetProgress();
            if (Level == 0) return;
            evolution.SecondWeapon = SecondWeapon;
            evolution.AddKillPoints(Points);
            evolution.CurrentEvolutionLevel = Level;
        }
    }

    public sealed class RelayRun : MonoBehaviour, IFieldReactions
    {
        private enum Mode { Playing, Dead, Won, Failed, Leaving }
        private Mode _mode;
        private RelayRange _range;
        private RelayRange.Room _room;
        private RelayCircuit _circuit;
        private IPauseSystem _shutdownPause;
        private RelayCheckpoint _checkpoint;
        private IEvolutionSystem _evolution;
        private DamageReceiverComponent _health;
        private PlayerDecisionLayer _input;
        private FieldMenu _menu;
        private WeaponLoadout _loadout;
        private ISceneStateSystem _scenes;
        public Vector3 EntrancePosition { get; private set; }
        private int _completed;
        private RelayRoute Route => _checkpoint.Route;
        public string Title => Route ? Route.title : "双区演练";
        private readonly HashSet<GameObject> _living = new();
        private int _kills;
        private int _wave;
        private float _nextWave;
        private RelayWorld _world;
        public RelayGrowth Growth { get; private set; }
        private bool ReadyForStation => _completed == _range.Approach.Length;
        public bool HasStationData => (_world & RelayWorld.StationData) != 0;
        public bool HasBlueprints => (_world & RelayWorld.StationBlueprints) != 0;
        private bool _debug;
        private string _lastMessage;

        public void Initialize(RelayRange range, RelayCheckpoint checkpoint, string error)
        {
            _range = range;
            _checkpoint = checkpoint;
            _world = checkpoint.World;
            _kills = checkpoint.Kills;
            var entity = GetComponent<BattleEntity>();
            _health = entity.Get<DamageReceiverComponent>();
            _input = entity.Get<PlayerDecisionLayer>();
            _menu = GetComponent<FieldMenu>();
            _loadout = entity.Get<WeaponLoadout>();
            _evolution = SystemRepository.Instance.GetSystem<IEvolutionSystem>();
            AwaitFireRelease();

            _completed = Route ? checkpoint.Completed : checkpoint.Has(RelayWorld.ClearedA) ? 1 : 0;
            if (error == null && (_completed < 0 || _completed > range.Approach.Length))
                error = "站前进度无效";
            if (error == null && !_loadout.Apply(checkpoint.Modules, _evolution.SecondWeapon, HasBlueprints)) error = "配装无效";
            _scenes = SystemRepository.Instance.GetSystem<ISceneStateSystem>();
            if (error == null && (_scenes.GetSavePointModel(RelayRange.SceneName, RelayRange.Entrance) == null ||
                                  _scenes.GetSavePointModel(RelayRange.SceneName, RelayRange.Station) == null))
                error = "请重新烘焙出生点";
            if (error == null && (!EnemyPrefabRegistry.TryGetPath(range.enemyType, out var path) ||
                                  !CResourceManager.Instance.LoadForScene<GameObject>(path)))
                error = "敌人资源缺失";
            if (error != null)
            {
                Fail(error);
                return;
            }
            ApplyGrowth(checkpoint.Growth);
            EntrancePosition = _scenes.GetSavePointModel(RelayRange.SceneName, RelayRange.Entrance).spawnPosition + range.EntranceOffset;
            _scenes.UnlockSavePoint(RelayRange.SceneName, RelayRange.Entrance);
            if (checkpoint.Has(RelayWorld.StationUnlocked))
                _scenes.UnlockSavePoint(RelayRange.SceneName, RelayRange.Station);
            for (int i = 0; i < _range.Gates.Length; i++)
                _range.Gates[i].SetActive(i >= _completed);
            _circuit = new RelayCircuit(range);
            entity.RegisterComponent<IFieldReactions>(this);
            ShowObjective();
        }

        private void Update()
        {
            if (_mode != Mode.Playing || _menu.ConsumedInput) return;
            var keys = Keyboard.current;
            if (_health.IsDead || transform.position.y < -5f)
            {
                string point = _checkpoint.AtStation ? "检修站" : "入口";
                Freeze(Mode.Dead, $"挑战失败    [Enter] 从{point}重试");
                return;
            }
            if (_input.WaitForFireRelease && Mouse.current?.leftButton.isPressed != true)
                _input.WaitForFireRelease = false;
            if (keys?.f3Key.wasPressedThisFrame == true) _debug = !_debug;

            var pos = transform.position;
            if (_circuit.Unlocked)
            {
                // The final walk is still part of B. Backtracking cannot replace
                // the pre-fight checkpoint or settle the encounter a second time.
                if (_circuit.Near(pos) && keys?.fKey.wasPressedThisFrame == true)
                    StartCoroutine(ShutDown());
            }
            else if (_room != null)
            {
                foreach (var target in _living)
                {
                    if (!target || target.transform.position.y < -5f)
                    {
                        Fail("目标丢失");
                        return;
                    }
                }
                if (_living.Count == 0 && Time.time >= _nextWave) SpawnWave();
            }
            else if (!ReadyForStation && _range.Approach[_completed].zone.Contains(pos))
            {
                _checkpoint = Capture(RelayRange.Entrance);
                Begin(_range.Approach[_completed]);
            }
            else if (ReadyForStation && _range.b.zone.Contains(pos))
            {
                // Lock the last safe loadout, even if the player sprinted past the station.
                UnlockStation();
                _checkpoint = Capture(RelayRange.Station);
                Begin(_range.b);
            }
            else if (ReadyForStation && _range.station.Contains(pos))
            {
                UnlockStation();
                _checkpoint = Capture(RelayRange.Station);
                if (keys?.fKey.wasPressedThisFrame == true)
                    _menu.OpenStation(RelayRange.Station, "检修站");
            }
            else if (NearEntrance && keys?.fKey.wasPressedThisFrame == true)
                _menu.OpenStation(RelayRange.Entrance, "入口");
            if (_mode == Mode.Playing) ShowObjective();
        }

        private bool NearEntrance => (transform.position - EntrancePosition).sqrMagnitude < 9f;

        private void UnlockStation()
        {
            if ((_world & RelayWorld.StationUnlocked) != 0) return;
            _world |= RelayWorld.StationUnlocked;
            if (Route)
            {
                var player = GetComponent<BattleEntity>();
                var stats = player.Get<StatComponent>();
                stats.SetBase("Shield", stats.GetValue("MaxShield"));
                _health.Heal(_health.MaxHealth);
                player.Get<WeaponAttackExecutor>().CurrentWeapon?.Get<WeaponMagazineExecutor>()?.Refill();
                _circuit.Say("检修平台 · 生命、护甲与弹匣已补满");
            }
            _scenes.UnlockSavePoint(RelayRange.SceneName, RelayRange.Station);
        }

        private RelayCheckpoint Capture(int anchor) => Capture(anchor, Growth);

        private RelayCheckpoint Capture(int anchor, RelayGrowth growth) => new(anchor, _world, _evolution.KillPoints,
            _evolution.CurrentEvolutionLevel, _kills, _loadout.Modules, growth, _evolution.SecondWeapon, Route, Route ? _completed : 0);

        private bool IsSafe(int anchor) =>
            _mode == Mode.Playing && _room == null && !_circuit.Unlocked && !_health.IsDead && _menu.IsOpen &&
            (anchor == RelayRange.Entrance ? NearEntrance :
                anchor == RelayRange.Station && ReadyForStation && _range.station.Contains(transform.position));

        public bool CollectBlueprints()
        {
            if (!IsSafe(RelayRange.Station) || HasBlueprints) return false;
            _world |= RelayWorld.StationBlueprints;
            return true;
        }

        public bool SelectSecond(WeaponId id, out string message)
        {
            message = "请在检修站更换二阶枪械";
            if (!IsSafe(RelayRange.Station) || _evolution.CurrentEvolutionLevel > 2) return false;
            message = LoadoutCatalog.Rejection(_loadout.Modules, id, HasBlueprints);
            if (message != null) return false;
            var stage = _evolution.Config.Resolve(2, id);
            message = "枪械资源缺失，原配装未变";
            if (stage?.weaponId != id || !WeaponEntityFactory.Available(id)) return false;
            if (_evolution.CurrentEvolutionLevel == 2 && id != _evolution.SecondWeapon)
            {
                var player = GetComponent<BattleEntity>();
                message = "请先收起能力枪，等待切换结束后再换装";
                if (_input.Abilities?.IsAnyActive == true || _input.Abilities?.IsSwitching == true ||
                    !player.Get<WeaponAttackExecutor>().TryReplace(id)) return false;
            }
            _evolution.SecondWeapon = id;
            message = _evolution.CurrentEvolutionLevel == 2
                ? $"当前枪械 · {stage.displayName}    /    保存后可继续"
                : $"已预选{stage.displayName}    /    {stage.needKillPoints} 点按 Q 进化";
            return true;
        }

        public bool CollectStationData()
        {
            if (!IsSafe(RelayRange.Station) || HasStationData) return false;
            _world |= RelayWorld.StationData;
            Growth = Growth.Collect();
            return true;
        }

        public bool Save(int anchor, out string message, RelaySkill purchase = RelaySkill.None)
        {
            message = "仅可在安全终端保存";
            if (!IsSafe(anchor)) return false;
            if ((SystemRepository.Instance.GetSystem<IGameManagerSystem>().Mode & RunningMode.SaveData) == 0)
            {
                message = "已禁用存档";
                return false;
            }

            if (purchase != RelaySkill.None && anchor != RelayRange.Station)
            {
                message = "请在检修站购买技能";
                return false;
            }
            if (!Growth.TrySettle(purchase, out var settled, out message)) return false;
            var next = Capture(anchor, settled);
            if (!RelaySaveStore.For(Route).TrySave(next, out message)) return false;
            _checkpoint = next;
            ApplyGrowth(settled);
            message = $"已保存{Title}    /    圆形数据 {Growth.Circular}    /    失落数据 {Growth.Lost}";
            return true;
        }

        private void ApplyGrowth(RelayGrowth next)
        {
            // A retry creates a new player. On the same player only grant newly purchased bonuses.
            var added = next.Skills & ~Growth.Skills;
            Growth = next;
            if (added == RelaySkill.None) return;
            var stats = GetComponent<BattleEntity>().Get<StatComponent>();
            if ((added & RelaySkill.Core) != 0)
            {
                stats.AddModifier("MaxHealth", new StatModifier(ModifierType.FlatAdd, RelayGrowth.HealthBonus));
                _health.Heal(RelayGrowth.HealthBonus);
            }
            if ((added & RelaySkill.Barrier) != 0)
            {
                stats.AddModifier("MaxShield", new StatModifier(ModifierType.FlatAdd, RelayGrowth.ArmorBonus));
                stats.SetBase("Shield", stats.GetValue("Shield") + RelayGrowth.ArmorBonus);
            }
            if ((added & RelaySkill.Power) != 0)
                _loadout.SetDamageBonus(RelayGrowth.DamagePercent);
        }

        private void Begin(RelayRange.Room room)
        {
            SystemRepository.Instance.GetSystem<ICombatStateSystem>().SetEncounter(true);
            _room = room;
            _wave = 0;
            SpawnWave();
        }

        private void SpawnWave()
        {
            int count = _room.waves[_wave];
            try
            {
                for (int slot = 0; slot < count; slot++)
                {
                    var point = _room.Slot(slot, transform.position);
                    if (Physics.CheckSphere(point, .55f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                        !Physics.Raycast(point, Vector3.down, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        Fail("出生位被阻挡");
                        return;
                    }
                    var enemy = SceneEventOrchestrator.SpawnEnemy(new SpawnEnemyParams
                    {
                        enemyType = _range.enemyType, spawnPosition = point, detectRadius = 60, patrolRadius = 0
                    }, OnKill, _room.Kind(_wave, slot));
                    if (!enemy)
                    {
                        Fail("敌人生成失败");
                        return;
                    }
                    _living.Add(enemy);
                    enemy.name = $"{_room.id}.{_wave + 1}.{slot + 1}";
                }
                _wave++;
                if (_room == _range.b)
                    _circuit.Say(_wave == 1 ? "匣纳向蓝环发射球，可击破蓝轨内的敌人" : "把酸液引到绿闸前，可溶开捷径");
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
                Fail("敌人初始化失败");
            }
        }

        private void OnKill(GameObject victim, int points)
        {
            if (!this || _mode != Mode.Playing || !_living.Remove(victim) || _health.Health <= 0) return;
            if (points > 0)
            {
                _kills++;
                Growth = Growth.CreditKill();
                _evolution.AddKillPoints(points);
            }
            if (_living.Count > 0) return;
            if (_wave < _room.waves.Length)
            {
                _nextWave = Time.time + 2f;
                return;
            }

            SystemRepository.Instance.GetSystem<ICombatStateSystem>().SetEncounter(false);
            bool final = _room == _range.b;
            _room = null;
            if (final) _circuit.Unlock();
            else
            {
                _range.Gates[_completed++].SetActive(false);
                if (ReadyForStation) _world |= RelayWorld.ClearedA;
                if (Route) _checkpoint = Capture(RelayRange.Entrance);
            }
        }

        bool IFieldReactions.Intercept(Vector3 start, Vector3 end)
        {
            if (_mode != Mode.Playing || _health.IsDead || _room != _range.b ||
                !RelayCircuit.Crosses(start, end, _range.Ring)) return false;
            // Damage invokes OnKill synchronously. Snapshot only active targets in
            // this encounter, before the flying orb returns to its original spot.
            var targets = new List<GameObject>();
            foreach (var enemy in _living)
                if (enemy && enemy.activeInHierarchy && _range.track.Contains(enemy.transform.position))
                    targets.Add(enemy);
            _circuit.Pulse(targets.Count);
            var damage = SystemRepository.Instance.GetSystem<IDamageSystem>();
            foreach (var target in targets)
                damage.ApplyDamage(DamageInfo.Create(target, 100, new(), attacker: gameObject));
            return true;
        }

        void IFieldReactions.AcidLanded(Vector3 center, float radius)
        {
            // A pool already in flight can still land after the last kill.
            if (_mode == Mode.Playing && !_health.IsDead && (_room == _range.b || _circuit.Unlocked))
                _circuit.Corrode(center, radius);
        }

        private System.Collections.IEnumerator ShutDown()
        {
            _mode = Mode.Won;
            _shutdownPause = SystemRepository.Instance.GetSystem<IPauseSystem>();
            _shutdownPause.PushPause(true);
            Show("正在切断主电源…", false);
            yield return _circuit.ShutDown();
            Show(Route ? Route.reveal : "「主电源已切断。演练结束。」", false);
            yield return new WaitForSecondsRealtime(Route ? 3f : 1.35f);
            _shutdownPause.PopPause();
            _shutdownPause = null;
            Freeze(Mode.Won, $"断电完成    {_kills} 击杀 · {_evolution.KillPoints} 点    {_evolution.CurrentStage?.displayName}");
        }

        private string Danger()
        {
            var player = GetComponent<BattleEntity>();
            if (player.Get<PlayerRestraint>().Held) return "被吞噬 · 即将喷出";
            foreach (var enemy in _living)
            {
                if (!enemy || !enemy.activeSelf) continue;
                var warning = enemy.GetComponent<BattleEntity>().Get<OrbisAttack>()?.Threat(transform.position);
                if (warning != null) return warning;
            }
            return player.Get<AcidPool.Contact>()?.Until > Time.time ? "脚下有酸液 · 立即移开" : null;
        }

        private void ShowObjective()
        {
            string message;
            string finalName = Route ? _range.b.id : "B 区";
            if (_circuit.Unlocked)
            {
                message = _circuit.Near(transform.position) ? "[F] 拉下断电拉杆" :
                    transform.position.z > _range.shutterZ ? "靠近尽头的黄色拉杆" :
                    _circuit.Open ? $"穿过中路捷径，到{finalName}尽头断电" : $"沿黄箭头从两侧绕行，到{finalName}尽头断电";
            }
            else if (_room != null)
            {
                string name = Route ? _room.id : _room.id + " 区";
                message = _living.Count == 0
                    ? $"{name}    下一波即将抵达"
                    : $"{name}    {_wave} / {_room.waves.Length}    剩余 {_living.Count}";
            }
            else if (Route)
            {
                message = ReadyForStation
                    ? _range.station.Contains(transform.position)
                        ? $"检修平台 · 已设重试点    [F] 检修站    越过橙线进入{finalName}"
                        : "沿箭头前往检修平台"
                    : $"跨过青线进入{_range.Approach[_completed].id}";
                if (NearEntrance) message = "苏醒舱    [F] 入口终端    " + message;
            }
            else if (NearEntrance) message = (_world & RelayWorld.StationUnlocked) != 0 ? "[F] 入口终端    可传送至检修站" :
                ReadyForStation ? "[F] 入口终端    沿箭头前往检修站" : "跨过青线进入 A 区    [F] 入口终端    [Esc] 暂停";
            else if (!ReadyForStation) message = "跨过青线进入 A 区    [Esc] 暂停";
            else if (_range.station.Contains(transform.position)) message = "已设重试点    [F] 检修站    越过橙线进入 B 区";
            else message = "A 区已清空    沿箭头前往检修站";

            if ((_room != null || _circuit.Unlocked) && Danger() is { } danger) message += "    " + danger;
            else if (_room == _range.b && _circuit.Near(transform.position)) message += "    拉杆锁定 · 清除全部波次";
            else if (_circuit.Caption is { } line) message += "\n" + line;
            else if (_room == _range.b && !_circuit.Open && transform.position.z > _range.shutterZ - 5)
                message += "    绿闸可酸蚀 · 两侧可绕行";
            if (_debug)
            {
                var area = _room?.id ?? (_range.station.Contains(transform.position) ? "检修站" : ReadyForStation ? "站前已清" : "入口");
                message = $"{area} · 存活 {_living.Count} · {_evolution.KillPoints} 点 · 待结算 {Growth.Pending} · 圆形 {Growth.Circular} · 失落 {Growth.Lost} · 快照 {(_checkpoint.AtStation ? "检修站" : "入口")} {_checkpoint.Points}";
            }
            if (message == _lastMessage) return;
            _lastMessage = message;
            Show(message, false);
        }

        private static void Show(string message, bool modal) =>
            CEventRouter.Instance.FireNow((int)GlobalEventId.TrialStatusChanged, message, modal);

        private void Fail(string error)
        {
            Debug.LogWarning($"[Relay] {error}");
            foreach (var enemy in _living)
            {
                if (!enemy) continue;
                enemy.SetActive(false);
                Destroy(enemy);
            }
            _living.Clear();
            Freeze(Mode.Failed, error + "    [Enter] 从重试点重试");
        }

        private void Freeze(Mode mode, string message)
        {
            _mode = mode;
            Show(message, true);
            _menu.Result(message, mode == Mode.Won ? "再来一局" : "从重试点重试", () => Leave(mode != Mode.Won));
        }

        private void AwaitFireRelease() =>
            _input.WaitForFireRelease = Mouse.current?.leftButton.isPressed == true;

        public void Restart() => Leave(false);

        private async void Leave(bool retry)
        {
            _mode = Mode.Leaving;
            var launch = SystemRepository.Instance.GetSystem<ILaunchSystem>();
            var start = SystemRepository.Instance.GetSystem<IGameStartSystem>();
            var next = await start.PrepareStartAsync(new GameStartRequest
            {
                Type = GameStartType.Relay,
                Checkpoint = retry ? _checkpoint : RelayCheckpoint.Start(Route)
            });
            if (this) launch.StartGameWithContext(next);
        }

        private void OnDestroy()
        {
            _shutdownPause?.PopPause();
            Show(string.Empty, false);
        }
    }
}
