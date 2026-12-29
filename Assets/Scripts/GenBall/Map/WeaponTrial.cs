using GenBall.CombatState;
using GenBall.UI;
using System.Collections.Generic;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Weapons.Accessory;
using GenBall.Event;
using GenBall.Event.Params;
using GenBall.Procedure.Execute;
using GenBall.Procedure.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using Yueyn.Event;
using Yueyn.Main;

namespace GenBall.Map
{
    // Local to a new game in YueynTestMap. Existing map enemies and GM spawns
    // grant points as usual, but never count towards clearing a wave.
    public sealed class WeaponTrial : MonoBehaviour
    {
        private static readonly int[] WaveSizes = { 3, 5, 6 };
        private readonly List<GameObject> _targets = new();
        private DamageReceiverComponent _health;
        private PlayerDecisionLayer _input;
        private int _wave;
        private bool _finished;
        private bool _restarting;
        private FieldMenu _menu;
        public bool WaveActive => _targets.Count > 0;

        private void Start()
        {
            var entity = GetComponent<BattleEntity>();
            _menu = GetComponent<FieldMenu>();
            _health = entity.Get<DamageReceiverComponent>();
            _input = entity.Get<PlayerDecisionLayer>();
            Show("火力试炼    [Enter] 开始第一波    [Esc] 暂停");
        }

        private void OnDestroy() => Show(string.Empty);

        private static void Show(string text, bool result = false) =>
            CEventRouter.Instance.FireNow((int)GlobalEventId.TrialStatusChanged, text, result);

        private void Update()
        {
            if (_restarting || _menu.ConsumedInput) return;
            var keyboard = Keyboard.current;
            bool enter = keyboard != null &&
                         (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
            if (!_finished && (_health.IsDead || transform.position.y < -16f))
            {
                Finish($"试炼失败    完成 {_wave - (_targets.Count > 0 ? 1 : 0)} / {WaveSizes.Length} 波");
                return;
            }
            if (_finished) return;

            if (_targets.Count > 0)
            {
                // A target that has fallen off the range cannot be reached again.
                if (_targets.RemoveAll(target => !target || target.transform.position.y < -16f) == 0) return;
                if (_targets.Count == 0) SystemRepository.Instance.GetSystem<ICombatStateSystem>().SetEncounter(false);
                if (_targets.Count > 0)
                    ShowRemaining();
                else if (_wave == WaveSizes.Length)
                {
                    var weapon = SystemRepository.Instance.GetSystem<IEvolutionSystem>()?.CurrentStage;
                    Finish($"试炼完成    {weapon?.displayName}");
                }
                else
                    Show($"第 {_wave} 波已清除    [Enter] 下一波");
                return;
            }

            if (enter && !_input.IsInputLocked && Time.timeScale > 0f)
                StartWave();
        }

        private void ShowRemaining() =>
            Show($"火力试炼    {_wave} / {WaveSizes.Length}    剩余 {_targets.Count}");

        private void StartWave()
        {
            if (!Camera.main) return;
            int count = WaveSizes[_wave];
            var forward = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            var slots = new List<Vector3>(count);
            // Validate the whole group first. A blocked spawn must not create a partial wave.
            for (int row = 0; row < 3 && slots.Count < count; row++)
            {
                for (int i = 0; i < 5 && slots.Count < count; i++)
                {
                    float offset = ((i + 1) / 2) * (i % 2 == 0 ? 1.6f : -1.6f);
                    var origin = transform.position + forward * (7f + row * 1.7f)
                                 + right * offset + Vector3.up * 2f;
                    // The test map starts the player about ten metres above the floor.
                    if (!Physics.Raycast(origin, Vector3.down, out var hit, 16f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.normal.y < .8f || hit.collider.GetComponentInParent<BattleEntity>()) continue;
                    var spot = hit.point + Vector3.up * .7f;
                    if (Physics.CheckSphere(spot, .55f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                        Physics.Linecast(transform.position + Vector3.up, spot,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    slots.Add(spot);
                }
            }

            if (slots.Count < count)
            {
                Show("请面向开阔地面    [Enter] 重试");
                return;
            }
            foreach (var spot in slots)
            {
                var enemy = SceneEventOrchestrator.SpawnEnemy(new SpawnEnemyParams
                    { spawnPosition = spot, detectRadius = 14f });
                if (!enemy)
                {
                    foreach (var spawned in _targets) Destroy(spawned);
                    _targets.Clear();
                    Show("敌人加载失败    [Enter] 重试");
                    return;
                }
                _targets.Add(enemy);
            }
            SystemRepository.Instance.GetSystem<ICombatStateSystem>().SetEncounter(true);
            _wave++;
            ShowRemaining();
        }

        private void Finish(string result)
        {
            _finished = true;
            _health.IsInvincible = true;
            _menu.Result(result, "再来一局", Restart);
            Show(result + "    [Enter] 再来一局", true);
        }

        private async void Restart()
        {
            _restarting = true;
            var start = SystemRepository.Instance.GetSystem<IGameStartSystem>();
            var context = await start.PrepareStartAsync(new GameStartRequest { Type = GameStartType.NewGame });
            if (this) SystemRepository.Instance.GetSystem<ILaunchSystem>().StartGameWithContext(context);
        }
    }
}
