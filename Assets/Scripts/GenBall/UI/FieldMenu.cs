using System;
using System.Linq;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Weapons;
using GenBall.BattleSystem.Weapons.Accessory;
using GenBall.Event;
using GenBall.Map;
using GenBall.Procedure.Execute;
using GenBall.Procedure.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using Yueyn.Event;
using Yueyn.Main;

namespace GenBall.UI
{
    // One owner per player for the popup, cursor and paired pause. Scene teardown
    // releases the pause even when a retry replaces the entire player.
    public sealed class FieldMenu : MonoBehaviour
    {
        private enum Page { Main, Equipment, Armory, Travel, Growth, Purchase, Save, Quit }
        private Page _page;
        private BonfireFormLogic _form;
        private BonfireFormView View => _form.View;
        private IPauseSystem _pause;
        private PlayerDecisionLayer _input;
        private WeaponLoadout _loadout;
        private int _openedFrame;
        private int _station = -1;
        private string _name, _summary, _retryLabel;
        private Action _retry;
        private bool _leaving;
        private bool _saving;
        private CanvasGroup _hud;
        private float _hudAlpha;
        private const string Keys = "↑ ↓  选择      Enter  确认      Esc  返回";
        public bool IsOpen => _form != null;
        public bool ConsumedInput => IsOpen || _openedFrame == Time.frameCount;

        private void Awake()
        {
            _pause = SystemRepository.Instance.GetSystem<IPauseSystem>();
            var entity = GetComponent<BattleEntity>();
            _input = entity.Get<PlayerDecisionLayer>();
            _loadout = entity.Get<WeaponLoadout>();
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public bool OpenStation(int id, string label)
        {
            if (!Open()) return false;
            _station = id;
            _name = label;
            CEventRouter.Instance.FireNow((int)GlobalEventId.InteractionReady);
            Main();
            CEventRouter.Instance.FireNow((int)GlobalEventId.BonfireUIReady);
            return true;
        }

        public void Result(string summary, string retryLabel, Action retry)
        {
            if (!Open()) return;
            _summary = summary;
            _retryLabel = retryLabel;
            _retry = retry;
            Main();
        }

        private bool Open()
        {
            if (IsOpen || _pause.IsLogicPaused) return false;
            _form = BonfireFormLogic.Open();
            if (!_form.View)
            {
                _form.CloseForm();
                _form = null;
                Debug.LogError("[FieldMenu] Missing station view");
                return false;
            }
            _openedFrame = Time.frameCount;
            _station = -1;
            _retry = null;
            CEventRouter.Instance.FireNow((int)GlobalEventId.InputLocked);
            _pause.PushPause(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _hud = FindAnyObjectByType<MainHudFormView>()?.GetComponentInParent<CanvasGroup>();
            if (_hud)
            {
                _hudAlpha = _hud.alpha;
                _hud.alpha = 0;
            }
            return true;
        }

        private void Main(string note = null)
        {
            _page = Page.Main;
            if (_station >= 0)
            {
                var evo = SystemRepository.Instance.GetSystem<IEvolutionSystem>();
                View.Page(_name, note ?? $"{evo.CurrentStage?.displayName}    /    {evo.KillPoints} 进化点    /    配件负载 {WeaponLoadout.Cost(_loadout.Modules)} / {WeaponLoadout.Budget}",
                    Keys + "      F  离站");
                View.Add("Equipment", "枪械配件", "更换本局配装", () => Equipment(_loadout.Modules));
                View.Add("Travel", "区域传送", "已解锁的传送点", Travel);
                var game = SystemRepository.Instance.GetSystem<IGameManagerSystem>();
                if (TryGetComponent<RelayRun>(out var run))
                {
                    var growth = run.Growth;
                    if (_station == RelayRange.Station && evo.CurrentEvolutionLevel <= 2)
                        View.Add("Armory", "二阶枪械", run.HasBlueprints ? evo.Stage(2)?.displayName : "领取霰弹枪和收束器蓝图",
                            () => Armory(run, evo.SecondWeapon));
                    if (_station == RelayRange.Station)
                        View.Add("Growth", "技能强化", $"圆形数据 {growth.Circular}    /    失落数据 {growth.Lost}", () => Growth(run));
                    if (_station == RelayRange.Station && !run.HasStationData)
                        View.Add("CollectData", "拾取失落数据", "检修站    /    仅一次", () =>
                            Main(run.CollectStationData() ? "已取得失落数据 × 1    /    保存后可继续" : "无法拾取"));
                    if ((game.Mode & RunningMode.SaveData) != 0)
                        View.Add("SaveRelay", run.Title == "双区演练" ? "保存演练" : "保存进度", $"{growth.Pending} 击杀待结算    /    +{growth.Income} 圆形数据", () => ConfirmSave(run));
                }
                else if (game.CurSaveIndex >= 0 && (game.Mode & RunningMode.SaveData) != 0)
                    View.Add("Rest", "休息并保存", "写入当前存档", Rest);
                View.Add("Resume", "离开终端", "F", Resume);
                View.Add("Pause", "游戏菜单", "返回主菜单或退出", () => { _station = -1; Main(); });
                return;
            }

            var relay = GetComponent<RelayRun>();
            bool result = _retry != null;
            View.Page(result ? "战斗报告" : "已暂停", result ? _summary : "返回主菜单或退出将丢失本局未保存的进度",
                result ? "↑ ↓  选择      Enter  确认" : Keys);
            if (result) View.Add("Retry", _retryLabel, "Enter", () => Leave(_retry));
            else View.Add("Resume", "继续游戏", "Esc", Resume);
            if (relay) View.Add("Restart", "重新开始", "N", () => Leave(relay.Restart));
            View.Add("Title", "返回主菜单", "T", Title);
            View.Add("Quit", "退出游戏", "X", ConfirmQuit);
        }

        private void ConfirmSave(RelayRun run)
        {
            _page = Page.Save;
            var g = run.Growth;
            View.Page($"保存{run.Title}？", $"结算 {g.Pending} 击杀    /    圆形数据 {g.Circular} → {g.Circular + g.Income}    /    失落数据 {g.Lost}", Keys);
            View.Add("ConfirmSave", "确认保存", $"覆盖原档，继续时从{_name}出发", () =>
            {
                run.Save(_station, out string message);
                Main(message);
            });
            View.Add("Cancel", "取消", "Esc", () => Main());
        }

        private void Growth(RelayRun run, string note = null, int selected = 0)
        {
            _page = Page.Growth;
            var g = run.Growth;
            View.Page("技能强化", note ?? $"圆形数据 {g.Circular}    +    待结算 {g.Pending} 击杀（{g.Income}）    /    失落数据 {g.Lost}",
                "选择技能查看详情    /    购买时自动结算并保存    /    Esc 返回");
            for (int i = 0; i < RelayGrowth.Nodes.Count; i++)
            {
                int index = i;
                var node = RelayGrowth.Nodes[i];
                var tag = g.Has(node.Id) ? "已购" : node.Requires == RelaySkill.None ? "基础" : "分支";
                var price = g.Has(node.Id) ? "" : $"    /    {node.Circular} 圆形" + (node.Lost > 0 ? $" + {node.Lost} 失落" : "");
                View.Add(node.Id.ToString(), $"{tag}    {node.Name}", node.Effect + price, () => Preview(run, index));
            }
            View.Add("Back", "返回检修站", "Esc", () => Main());
            View.Move(selected);
        }

        private void Preview(RelayRun run, int index)
        {
            var node = RelayGrowth.Nodes[index];
            var g = run.Growth;
            if (!g.TrySettle(node.Id, out var next, out var error))
            {
                Growth(run, $"{node.Name}    /    {error}", index);
                return;
            }
            if ((SystemRepository.Instance.GetSystem<IGameManagerSystem>().Mode & RunningMode.SaveData) == 0)
            {
                Growth(run, "存档已禁用，无法购买", index);
                return;
            }
            _page = Page.Purchase;
            View.Page(node.Name + "    /    " + node.Effect,
                $"结算 {g.Pending} 击杀后    /    圆形数据 {g.Circular + g.Income} → {next.Circular}    /    失落数据 {g.Lost} → {next.Lost}",
                $"购买将覆盖上次{run.Title}存档，继续时从检修站出发");
            View.Add("Cancel", "取消", "Esc", () => Growth(run, null, index));
            View.Add("ConfirmPurchase", "购买并保存", $"消耗 {node.Circular} 圆形数据" + (node.Lost > 0 ? $" + {node.Lost} 失落数据" : ""), () =>
            {
                if (run.Save(_station, out string message, node.Id))
                    message = $"已保存 · {node.Name}    /    剩余圆形数据 {next.Circular}    /    失落数据 {next.Lost}";
                Growth(run, message, index);
            });
        }

        private void ConfirmQuit()
        {
            _page = Page.Quit;
            View.Page("退出游戏？", "本局未保存的进度将丢失", Keys);
            View.Add("Cancel", "取消", "Esc", () => Main());
            View.Add("ConfirmQuit", "确认退出", "关闭游戏", Quit);
        }

        private void Travel()
        {
            _page = Page.Travel;
            var points = SystemRepository.Instance.GetSystem<ISceneStateSystem>()
                .GetUnlockedSavePointModels(gameObject.scene.name).Where(p => p.id != _station).OrderBy(p => p.id).ToArray();
            View.Page("区域传送", points.Length == 0 ? "暂无其他已解锁的传送点" : $"当前位置    /    {_name}", Keys);
            foreach (var point in points)
            {
                var label = string.IsNullOrWhiteSpace(point.displayName) ? "入口" : point.displayName;
                View.Add("Travel" + point.id, label, $"节点  {point.id:00}", () =>
                {
                    if (SystemRepository.Instance.GetSystem<ITeleportSystem>().Teleport(new TeleportRequestInfo
                        { SceneName = gameObject.scene.name, SavePointIndex = point.id })) Resume();
                    else Main("传送失败，请检查目的地");
                });
            }
            View.Add("Back", "返回", "Esc", () => Main());
        }

        private void Armory(RelayRun run, WeaponId draft, string note = null)
        {
            _page = Page.Armory;
            var evo = SystemRepository.Instance.GetSystem<IEvolutionSystem>();
            var current = evo.Stage(2);
            View.Page("二阶枪械", note ?? $"已配置 · {current?.displayName}    /    {current?.needKillPoints} 进化点",
                evo.CurrentEvolutionLevel == 1 ? $"确认后离站，满 {current?.needKillPoints} 点按 Q 进化    /    Esc 取消" :
                "换枪后弹匣补满，阶段和进化点不变    /    Esc 取消");
            if (!run.HasBlueprints)
                View.Add("Blueprints", "领取蓝图", "集束霰弹枪 ＋ 收束器    /    免费", () =>
                    Armory(run, draft, run.CollectBlueprints() ? "已解锁霰弹枪和收束器    /    选择枪型后确认" : "无法领取蓝图"));

            void Option(WeaponId id, string hint)
            {
                var stage = evo.Config.Resolve(2, id);
                bool locked = id == WeaponId.Shotgun && !run.HasBlueprints;
                string tag = locked ? "未解锁" : draft == id ? "已选" : "备选";
                View.Add("Choose" + id, $"{tag}    {stage?.displayName}", hint, () =>
                {
                    if (locked) Armory(run, draft, "请先领取蓝图");
                    else Armory(run, id);
                });
            }
            Option(WeaponId.Rifle, "持续连射    /    中距离");
            Option(WeaponId.Shotgun, "单击发射多颗弹丸    /    近距离");
            View.Add("ApplyGun", "确认枪型", "应用并返回", () =>
            {
                if (run.SelectSecond(draft, out var message)) Main(message);
                else Armory(run, draft, message);
            });
            View.Add("Back", "取消", "放弃枪型修改", () => Main());
            if (run.HasBlueprints) View.Move(draft == WeaponId.Shotgun ? 1 : 0);
        }

        private void Equipment(GunModule draft, string note = null, int selected = 0)
        {
            _page = Page.Equipment;
            var second = SystemRepository.Instance.GetSystem<IEvolutionSystem>().SecondWeapon;
            bool unlocked = TryGetComponent<RelayRun>(out var relay) && relay.HasBlueprints;
            View.Page("枪械配件", note ?? $"负载  {WeaponLoadout.Cost(draft)} / {WeaponLoadout.Budget}    /    辅助槽和核心槽各装一件", Keys);
            var modules = LoadoutCatalog.Modules.Where(spec => unlocked || spec.Id != GunModule.Choke).ToArray();
            for (int i = 0; i < modules.Length; i++)
            {
                int index = i;
                var spec = modules[i];
                var state = (draft & spec.Id) != 0 ? "已装" : "空闲";
                string slot = spec.Slot == ModuleSlot.Utility ? "辅助" : "核心";
                View.Add(spec.Id.ToString(), $"{state}    {spec.Name}", $"{spec.Effect}    /    {slot} {spec.Cost}",
                    () => Equipment(draft ^ spec.Id, null, index));
            }
            View.Add("Apply", "确认配装", "应用并返回", () =>
            {
                if (_loadout.Apply(draft, second, unlocked)) Main(relay &&
                    (SystemRepository.Instance.GetSystem<IGameManagerSystem>().Mode & RunningMode.SaveData) != 0
                    ? "配装已生效    /    保存后可继续" : "配装已生效    /    仅本局保留");
                else Equipment(draft, LoadoutCatalog.Rejection(draft, second, unlocked), modules.Length);
            });
            View.Add("Back", "取消", "放弃修改", () => Main());
            View.Move(selected);
        }

        private async void Rest()
        {
            if (_saving) return;
            _saving = true;
            View.Page("正在保存", "请稍候", "");
            var game = SystemRepository.Instance.GetSystem<IGameManagerSystem>();
            var data = (game.GetProvider("Player") as GenBall.Player.PlayerSaveDataProvider)?.RuntimeData;
            int previous = data?.lastSavePointIndex ?? -1;
            if (data != null) data.lastSavePointIndex = _station;
            bool ok = await game.SaveGame();
            if (!ok && data != null) data.lastSavePointIndex = previous;
            if (!this || !IsOpen) return;
            _saving = false;
            if (!ok) { Main("保存失败，请重试"); return; }
            var entity = GetComponent<BattleEntity>();
            var health = entity.Get<DamageReceiverComponent>();
            health.Heal(health.MaxHealth);
            var stats = entity.Get<StatComponent>();
            stats.SetBase("Shield", stats.GetValue("MaxShield"));
            CEventRouter.Instance.FireNow((int)GlobalEventId.PlayerRested);
            Resume();
        }

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys == null || _leaving || _saving || _openedFrame == Time.frameCount) return;
            if (!IsOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame && !_input.MenuLocked && Open()) Main();
                return;
            }

            if (keys.escapeKey.wasPressedThisFrame)
            {
                if (_page == Page.Purchase) Growth(GetComponent<RelayRun>());
                else if (_page != Page.Main) Main();
                else if (_retry == null) Resume();
            }
            else if (keys.fKey.wasPressedThisFrame && _station >= 0 && _page != Page.Quit) Resume();
            else if (_page == Page.Main && keys.tKey.wasPressedThisFrame) Title();
            else if (_page == Page.Main && keys.nKey.wasPressedThisFrame && TryGetComponent<RelayRun>(out var relay)) Leave(relay.Restart);
            else if (_page == Page.Main && keys.xKey.wasPressedThisFrame) ConfirmQuit();
            else if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) View.Move(-1);
            else if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) View.Move(1);
            else if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) View.Confirm();
        }

        private void Title() => Leave(SystemRepository.Instance.GetSystem<ILaunchSystem>().ReturnToTitle);

        private void Leave(Action action)
        {
            if (_leaving) return;
            _leaving = true;
            var group = _form.BoundForm.GetComponent<CanvasGroup>();
            group.alpha = 0;
            group.blocksRaycasts = group.interactable = false;
            action();
        }

        private void Resume()
        {
            if (_leaving || !IsOpen) return;
            Release();
            _openedFrame = Time.frameCount;
            _input.WaitForFireRelease = Mouse.current?.leftButton.isPressed == true;
            CEventRouter.Instance.FireNow((int)GlobalEventId.InputUnlocked);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Release()
        {
            if (!IsOpen) return;
            _form.CloseForm();
            _form = null;
            if (_hud) _hud.alpha = _hudAlpha;
            _pause.PopPause();
        }

        private void OnDestroy() => Release();
    }
}
