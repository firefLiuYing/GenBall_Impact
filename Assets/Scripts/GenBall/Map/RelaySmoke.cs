#if GENBALL_RELAY_SMOKE
using System.Collections;
using System.Linq;
using GenBall.BattleSystem;
using GenBall.BattleSystem.AbilityWeapon;
using GenBall.BattleSystem.AbilityWeapon.StackGun;
using GenBall.Enemy;
using GenBall.BattleSystem.Bullets;
using UnityEngine.EventSystems;
using GenBall.BattleSystem.Executors;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Weapons;
using GenBall.BattleSystem.Weapons.Accessory;
using GenBall.BattleSystem.Weapons.Components.Ammo;
using GenBall.Procedure.Game;
using GenBall.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Yueyn.Base.ReferencePool;
using Yueyn.Main;

namespace GenBall.Map
{
    // Only compiled into BuildRelaySmoke. Exercise the Windows bundle loader and real
    // input bindings. Warp between rooms and inject damage to isolate run lifecycle.
    public sealed class RelaySmoke : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var runner = new GameObject("RelaySmoke");
            DontDestroyOnLoad(runner);
            runner.AddComponent<RelaySmoke>();
        }

        private static T[] All<T>() where T : Object => FindObjectsByType<T>(FindObjectsSortMode.None);
        private static RelayRun Run => FindAnyObjectByType<RelayRun>();
        private static BattleEntity Player => Run.GetComponent<BattleEntity>();
        private static WeaponAttackExecutor Weapon => Player.Get<WeaponAttackExecutor>();
        private static IEvolutionSystem Evo => SystemRepository.Instance.GetSystem<IEvolutionSystem>();
        private static IPauseSystem Pause => SystemRepository.Instance.GetSystem<IPauseSystem>();
        private static BattleEntity[] Enemies => All<BattleEntity>().Where(e => e.Get<EnemyDecisionLayer>() != null).ToArray();
        private static bool Gate => FindAnyObjectByType<RelayRange>().gate.activeSelf;
        private static string Status => GameObject.Find("TxtTrial").GetComponent<Text>().text;

        private static void Capture(string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            // Batch players have no visible back buffer. Composite the world, gun and UI offscreen.
            var buffer = RenderTexture.GetTemporary(1280, 720, 24);
            var previous = RenderTexture.active;
            var image = new Texture2D(buffer.width, buffer.height, TextureFormat.RGB24, false);
            try
            {
                Canvas.ForceUpdateCanvases();
                foreach (var camera in Camera.allCameras.OrderBy(c => c.depth))
                {
                    var original = camera.targetTexture;
                    camera.targetTexture = buffer;
                    try { camera.Render(); }
                    finally { camera.targetTexture = original; }
                }
                RenderTexture.active = buffer;
                image.ReadPixels(new Rect(0, 0, buffer.width, buffer.height), 0, 0);
                System.IO.File.WriteAllBytes("Logs/Relay-" + name + ".png", image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(buffer);
                Destroy(image);
            }
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup > 110f) Check(false, "timeout");
        }

        private static void Check(bool value, string label)
        {
            if (!value)
            {
                Debug.LogError("[Smoke] FAIL " + label);
                Application.Quit(2);
                throw new System.InvalidOperationException(label);
            }
            Debug.Log("[Smoke] OK " + label);
        }

        private static IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return null;
        }

        private static void Fire(bool held) => InputSystem.QueueStateEvent(Mouse.current,
            new MouseState().WithButton(MouseButton.Left, held));

        private static IEnumerator Warp(float z, float y = 1.1f)
        {
            var body = Run.GetComponent<Rigidbody>();
            body.velocity = Vector3.zero;
            body.position = new Vector3(0, y, z);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
        }

        private static void Kill(BattleEntity entity)
        {
            var damage = DamageInfo.Create(entity.gameObject, 9999, new(), attacker: Player.gameObject);
            entity.Get<DamageReceiverComponent>().TakeDamage(damage);
            ReferencePool.Release(damage);
        }

        private static IEnumerator Reload(Key key, int level, int points)
        {
            var old = Run;
            yield return Press(key);
            yield return new WaitUntil(() => Run && Run != old);
            yield return new WaitForSecondsRealtime(.3f);
            var hud = All<MainHudFormView>().Single();
            Check(All<RelayRun>().Length == 1 && All<WeaponAssembly>().Length == 1 &&
                  All<PlayerInput>().Length == 1 && hud.ImgAim.gameObject.activeInHierarchy &&
                  Pause.StackDepth == 0 && Time.timeScale == 1 && !Player.Get<PlayerDecisionLayer>().IsInputLocked &&
                  ((BulletSystem)SystemRepository.Instance.GetSystem<IBulletSystem>()).ActiveCount == 0,
                  "single player, weapon, HUD and input, no bullets");
            Check(Evo.CurrentEvolutionLevel == level && Evo.KillPoints == points &&
                  Weapon.CurrentWeapon.name == "Weapon_" + Evo.CurrentStage.weaponId &&
                  Enemies.Length == 0 && Gate == (points == 0) &&
                  Mathf.Abs(Run.transform.position.z - (points == 0 ? -2 : 22)) < .5f,
                  $"restored L{level} points={points} HUD={hud.TxtKillPoints.text} gun={Weapon.CurrentWeapon.name}");
        }

        private static IEnumerator ClearA()
        {
            yield return Warp(3);
            Check(Enemies.Length == 1 && Gate, "A first wave");
            Capture("A");
            yield return Warp(-1);
            yield return Warp(3);
            Check(Enemies.Length == 1, "re-entry");
            var target = Enemies.Single();
            target.gameObject.SetActive(false);
            yield return null;
            Check(Gate && Evo.KillPoints == 0, "hide is not death");
            target.gameObject.SetActive(true);
            Kill(target);
            Kill(target);
            yield return new WaitForSeconds(2.2f);
            Check(Enemies.Length == 2 && Gate && Evo.KillPoints == 10, "A second wave");
            foreach (var e in Enemies) Kill(e);
            yield return null;
            Check(!Gate && Evo.KillPoints == 30, "A clear");
        }

        private static IEnumerator WalkTo(float z)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W));
            yield return new WaitUntil(() => Run.transform.position.z >= z || Pause.IsLogicPaused);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return new WaitForSecondsRealtime(.2f);
            Check(!Pause.IsLogicPaused, $"walk to {z}");
        }

        // Rotate only the muzzle. Damage, spread, collision, cooldown, ammo and AI
        // all run on the same systems as in the playable build.
        private static IEnumerator ShootUntil(int points)
        {
            int shots = 0;
            while (Evo.KillPoints < points && !Pause.IsLogicPaused)
            {
                var weapon = Weapon.CurrentWeapon.GetComponent<WeaponAssembly>();
                var info = Weapon.CurrentWeapon.Get<WeaponMagazineExecutor>().GetDisplayInfo();
                var origin = Camera.main.transform.position;
                var target = Enemies.OrderByDescending(e => e.Get<OrbisControl>().Kind == OrbisKind.Bomber)
                    .ThenBy(e => (e.transform.position - origin).sqrMagnitude).FirstOrDefault();
                if (!Weapon.IsReloading && info.CurrentValue == 0)
                    yield return Press(Key.R);
                else if (!target || Weapon.IsReloading || Weapon.IsSwitching)
                    yield return null;
                else
                {
                    weapon.BulletSpawnPoint.forward = target.transform.position - origin;
                    Fire(true);
                    yield return null;
                    Fire(false);
                    yield return new WaitForSecondsRealtime(weapon.FireInterval + .04f);
                    shots++;
                }
            }
            Check(Evo.KillPoints == points, $"assisted gun={Weapon.CurrentWeapon.name} shots={shots} points={Evo.KillPoints} hp={Player.Get<DamageReceiverComponent>().Health}");
        }

        private static IEnumerator Finish(bool evolve)
        {
            yield return WalkTo(26.5f);
            Check(Enemies.Length == 5, "B first wave");
            Capture(Evo.CurrentStage.weaponId == WeaponId.Shotgun ? "M5Combat" : evolve ? "Rifle" : "B");
            yield return ShootUntil(80);
            if (evolve) yield return Press(Key.Q);
            else yield return Press(Key.R);
            yield return new WaitUntil(() => Enemies.Length > 0 || Pause.IsLogicPaused);
            Check(Enemies.Length == 6 && Evo.KillPoints == 80 && Evo.CurrentEvolutionLevel == (evolve ? 3 : 1),
                  "B final wave " + Weapon.CurrentWeapon.name);
            yield return ShootUntil(140);
            Check(!Pause.IsLogicPaused && Status.Contains("绕行"), "all-gun clear unlocks bypass without auto-win");
            yield return WalkTo(38);
            Capture("M7Bypass");
            yield return Strafe(Key.D, 6.2f);
            yield return WalkTo(45.8f);
            yield return Strafe(Key.A, .4f);
            yield return PullLever();
            Check(Pause.StackDepth == 1 && Evo.KillPoints == 140 && Status.Contains("14"), "victory " + Status);
        }

        private static IEnumerator Strafe(Key key, float x)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
            float limit = Time.time + 4;
            yield return new WaitUntil(() => Time.time > limit || Pause.IsLogicPaused ||
                (key == Key.D ? Player.transform.position.x >= x : Player.transform.position.x <= x));
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return new WaitForSecondsRealtime(.15f);
            Check(Mathf.Abs(Player.transform.position.x - x) < 1.4f, "strafe to " + Player.transform.position);
        }

        private static IEnumerator PullLever()
        {
            Check(Status.Contains("[F] 拉下") && Pause.StackDepth == 0, "lever ready at " + Player.transform.position + " " + Status);
            Capture("M7Lever");
            yield return Press(Key.F);
            yield return Press(Key.F);
            Check(Pause.StackDepth == 1 && Status.Contains("主电源") && !GameObject.Find("Retry"), "one shutdown subtitle despite double F");
            yield return new WaitForSecondsRealtime(.45f);
            var range = FindAnyObjectByType<RelayRange>();
            Check(!GameObject.Find("Discharge") && !GameObject.Find("Power") && range.endSignals.Length == 3 &&
                range.endSignals.All(s => s.sharedMaterial == range.casing) && Status.Contains("已切断"), "rail and three signal lights off");
            Capture("M7Off");
            if (Run.Title == "假日出")
            {
                Check(Status.Contains("地下照明设备 07"), "sunrise reveal");
                Capture("M8Off");
                yield return new WaitForSecondsRealtime(1.7f);
            }
            yield return new WaitForSecondsRealtime(1.45f);
            yield return Press(Key.F);
            Check(GameObject.Find("Retry") && Status.Contains("断电完成") && Pause.StackDepth == 1, "single result after shutdown");
            Capture("M7Result");
        }

        private static IAbilityWeaponSystem Ability => SystemRepository.Instance.GetSystem<IAbilityWeaponSystem>();
        private static WeaponLoadout Kit => Player.Get<WeaponLoadout>();

        private static void Click(string id)
        {
            var button = GameObject.Find(id).GetComponent<Button>();
            var canvas = button.GetComponentInParent<Canvas>();
            Canvas.ForceUpdateCanvases();
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, button.transform.position)
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            var handler = hits.Count > 0 ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) : null;
            if (handler != button.gameObject || !button.interactable)
                Debug.LogError($"[Smoke] {id} depth={button.image.depth} pos={pointer.position} hits={string.Join(",", hits.Select(h => h.gameObject.name))}");
            Check(handler == button.gameObject && button.interactable, "pointer hits " + id);
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static IEnumerator Station()
        {
            var player = Player;
            Click("Equipment");
            // The two new rows need a render pass to acquire a graphic depth for raycasting.
            yield return null;
            Click("QuickReload");
            Click("ShieldAmp");
            Click("Apply");
            var stats = Weapon.CurrentWeapon.Get<StatComponent>();
            Check(Kit.Amplified && stats.GetValue("Damage") == 75, "full shield damage");
            Player.Get<StatComponent>().SetBase("Shield", 95);
            Check(!Kit.Amplified && stats.GetValue("Damage") == 50, "shield condition removed");
            Player.Get<StatComponent>().SetBase("Shield", 100);
            Click("Equipment");
            Click("Overdrive");
            Click("Apply");
            Check(Kit.Amplified && GameObject.Find("Apply"), "overload rejected");
            Click("ShieldAmp");
            Capture("Equipment");
            Click("Apply");
            Check(Kit.Modules == (GunModule.QuickReload | GunModule.Overdrive), "loadout applied");
            Click("Equipment");
            Click("QuickReload");
            yield return Press(Key.Escape);
            Check(Kit.Has(GunModule.QuickReload), "cancel keeps selection");
            Click("Travel");
            Capture("Travel");
            Click("Travel0");
            yield return new WaitForSecondsRealtime(.12f);
            Check(Pause.StackDepth == 0 && Mathf.Abs(player.transform.position.z + 2) < .4f, "return to entrance");
            yield return Press(Key.F);
            Click("Travel");
            Click("Travel1");
            yield return new WaitForSecondsRealtime(.12f);
            Check(Player == player && Mathf.Abs(player.transform.position.z - 22) < .4f &&
                All<MainHudFormView>().Length == 1 && All<PlayerInput>().Length == 1 &&
                !Gate && Evo.KillPoints == 30 && Enemies.Length == 0, "same player and HUD after round trip");
        }

        private static IEnumerator Absorb()
        {
            InputSystem.QueueStateEvent(Mouse.current, new MouseState().WithButton(MouseButton.Right, true));
            yield return null;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState());
            yield return null;
        }

        private static void PlaceOrb(BattleEntity orb, float distance, float offset = 0)
        {
            var cam = Camera.main.transform;
            var body = orb.GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeAll;
            var pos = cam.position + cam.forward * distance + cam.right * offset;
            orb.GetComponent<BattleSystem.Mover.RigidbodyMover>().Teleport(pos, Quaternion.identity);
            Physics.SyncTransforms();
        }

        private static IEnumerator StackGun()
        {
            yield return Warp(3);
            var target = Enemies.Single();
            target.Get<StatComponent>().SetBase("CurrentHealth", 61);
            yield return Press(Key.Tab);
            yield return new WaitForSeconds(.35f);
            Check(Ability.IsAnyActive && !Weapon.CurrentWeapon.gameObject.activeSelf, "Tab equips stack gun");
            PlaceOrb(target, 4);
            yield return Absorb();
            Check(!target.gameObject.activeSelf && Ability.CapturedCount == 1 && Gate && Evo.KillPoints == 0,
                "capture last enemy without clearing");
            yield return new WaitForSeconds(.15f);
            Capture("Stack");
            yield return Press(Key.Tab);
            yield return new WaitForSeconds(.35f);
            Check(target.gameObject.activeSelf && target.Get<DamageReceiverComponent>().Health == 61 &&
                Weapon.CurrentWeapon.gameObject.activeSelf && Ability.GetCooldownRemaining(AbilityWeaponId.StackGun) > 0,
                "cancel restores HP, gun and cooldown");
            Kill(target);
            yield return new WaitForSeconds(2.2f);
            foreach (var enemy in Enemies) Kill(enemy);
            yield return null;
            Check(!Gate && Ability.GetCooldownRemaining(AbilityWeaponId.StackGun) == 0, "clearing A resets cooldown");
            yield return Warp(22);
            yield return Warp(27);
            var targets = Enemies;
            yield return Press(Key.Tab);
            yield return new WaitForSeconds(.35f);
            Check(Ability.IsAnyActive && targets.Length == 5, "B ability equipped");
            for (int i = 0; i < targets.Length; i++) PlaceOrb(targets[i], 4 + i * 1.5f, 5);
            PlaceOrb(targets[0], 3);
            yield return Absorb();
            Check(!targets[0].gameObject.activeSelf, $"first capture count={Ability.CapturedCount} camera={Camera.main.transform.position} pos={targets[0].transform.position}");
            PlaceOrb(targets[1], 3);
            yield return Absorb();
            yield return new WaitForSeconds(.14f);
            Capture("StackFull");
            Check(Ability.CapturedCount == 2 && !targets[0].gameObject.activeSelf && !targets[1].gameObject.activeSelf,
                $"two captured roots count={Ability.CapturedCount} pos={targets[1].transform.position}");
            PlaceOrb(targets[2], 4);
            Fire(true);
            yield return null;
            Fire(false);
            yield return new WaitForSeconds(.45f);
            Check(!targets[1] && !targets[2] && targets[0] && Ability.CapturedCount == 1 && Evo.KillPoints == 50,
                "LIFO impact credits both victims exactly once");
            foreach (var enemy in Enemies) Kill(enemy);
            Fire(true);
            yield return null;
            Fire(false);
            yield return new WaitForSeconds(1.8f);
            Check(Enemies.Length == 1 && targets[0].gameObject.activeSelf && Evo.KillPoints == 70,
                "miss restores last target");
            Kill(Player);
            yield return null;
            yield return Reload(Key.Enter, 1, 30);
            yield return Warp(27);
            yield return Press(Key.Tab);
            yield return new WaitForSeconds(.35f);
            PlaceOrb(Enemies[0], 3);
            yield return Absorb();
            Check(Ability.CapturedCount == 1, "captured before death");
            Kill(Player);
            yield return null;
            yield return Reload(Key.Enter, 1, 30);
            Check(!Ability.IsAnyActive && Ability.CapturedCount == 0 &&
                Ability.GetCooldownRemaining(AbilityWeaponId.StackGun) == 0, "death clears captured orbs and cooldown");
            yield return Press(Key.Escape);
            yield return Reload(Key.N, 1, 0);
        }

        private static int Ammo => Weapon.CurrentWeapon.Get<WeaponMagazineExecutor>().GetDisplayInfo().CurrentValue;

        private static IEnumerator CombatRules()
        {
            yield return Press(Key.F);
            Click("Equipment");
            yield return null;
            Click("Incendiary");
            Click("QuickReload");
            Capture("Incendiary");
            Click("Apply");
            Click("Resume");
            yield return null;
            Check(Kit.Has(GunModule.Incendiary) && WeaponLoadout.Cost(Kit.Modules) == 3, "incendiary equipped");
            Fire(true);
            yield return new WaitForSeconds(.1f);
            Fire(false);
            yield return Press(Key.R);
            int before = Ammo;
            var start = Player.transform.position;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Space, Key.D));
            yield return new WaitForSeconds(.1f);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return null;
            Check(Weapon.IsReloading && Player.transform.position.y > start.y + .1f &&
                Player.transform.position.x > start.x + .1f, $"jump and strafe during reload {start} -> {Player.transform.position}");
            var dash = Player.Get<PlayerDashExecutor>();
            var hp = Player.Get<DamageReceiverComponent>();
            yield return Press(Key.LeftShift);
            Check(dash.IsDashing && hp.IsInvincible && !Player.Get<PlayerJumpExecutor>().IsJumping &&
                !Weapon.IsReloading && Ammo == before, "air dash interrupts jump and reload without refilling");
            yield return Press(Key.Tab);
            yield return Press(Key.Space);
            yield return Press(Key.R);
            yield return new WaitForSeconds(.35f);
            Check(Player.transform.position.z > start.z + .5f && !dash.IsDashing && !hp.IsInvincible &&
                !Ability.IsSwitching && !Ability.IsAnyActive && !Weapon.IsReloading && !Player.Get<PlayerJumpExecutor>().IsJumping,
                $"dash displacement and blocked inputs {Player.transform.position}");
            yield return Press(Key.R);
            yield return Press(Key.Tab);
            yield return new WaitForSeconds(.3f);
            Check(!Weapon.IsReloading && Ability.IsAnyActive && Ammo == before, "Tab interrupts reload without refilling");
            yield return Press(Key.R);
            yield return Press(Key.Tab);
            yield return new WaitForSeconds(.3f);
            Check(!Ability.IsAnyActive && !Weapon.IsReloading && Ammo == before, "no hidden reload");

            yield return new WaitUntil(() => !Ability.IsSwitching && !Weapon.IsSwitching);
            yield return Warp(3);
            var target = Enemies.Single();
            PlaceOrb(target, 4);
            Weapon.CurrentWeapon.GetComponent<WeaponAssembly>().BulletSpawnPoint.forward =
                target.transform.position - Camera.main.transform.position;
            var burn = target.Get<BurnEffect>();
            var victim = target.Get<DamageReceiverComponent>();
            Fire(true);
            yield return null;
            Fire(false);
            float deadline = Time.time + .35f;
            yield return new WaitUntil(() => victim.Health < 100 || Time.time >= deadline);
            Check(victim.Health == 50 && burn.Remaining == 5, $"pistol ignites once hp={victim.Health} ticks={burn.Remaining}");
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(.6f);
            Check(victim.Health == 50 && burn.Remaining == 5, "pause freezes burn");
            yield return Press(Key.Escape);
            // Supply the threshold early to destroy the firing gun before the kill.
            Evo.AddKillPoints(30);
            yield return Press(Key.R);
            Check(Weapon.IsReloading, "reload before evolution");
            yield return Press(Key.Q);
            yield return Press(Key.Tab);
            yield return Press(Key.LeftShift);
            yield return new WaitForSeconds(.42f);
            Check(Evo.CurrentEvolutionLevel == 2 && !Ability.IsAnyActive && !dash.IsDashing &&
                !Weapon.IsReloading && burn.Remaining == 4 && victim.Health == 40, "Q interrupts reload, blocks Tab and dash, preserves burn");
            Capture("Burn");
            yield return new WaitForSeconds(1.6f);
            Check(!target && Evo.KillPoints == 40 && Gate, "burn kill after evolution grants exactly ten points");
            yield return new WaitForSeconds(2.1f);
            Check(Enemies.Length == 2, "burn advances wave");
            foreach (var enemy in Enemies)
                SystemRepository.Instance.GetSystem<IDamageSystem>().ApplyDamage(DamageInfo.Create(enemy.gameObject, 500, new()));
            yield return null;
            Check(!Gate && Evo.KillPoints == 40, "uncredited deaths clear encounter without granting points");
            var damage = SystemRepository.Instance.GetSystem<IDamageSystem>();
            var stats = Player.Get<StatComponent>();
            damage.ApplyDamage(DamageInfo.Create(Player.gameObject, 10, new()));
            var message = GameObject.Find("Damage").GetComponent<Text>();
            Check(message.text == "护甲受损" && stats.GetValue("Shield") == 90 && hp.Health == 100, "shield absorbs hit");
            damage.ApplyDamage(DamageInfo.Create(Player.gameObject, 95, new()));
            Check(message.text == "护甲破裂" && stats.GetValue("Shield") == 0 && hp.Health == 95, "shield break and overflow");
            yield return new WaitForSeconds(.85f);
            damage.ApplyDamage(DamageInfo.Create(Player.gameObject, 10, new()));
            Check(message.text == "受击" && hp.Health == 85, "unarmored hit feedback");
            yield return Press(Key.Escape);
            yield return Reload(Key.N, 1, 0);
            Check(Kit.Modules == GunModule.None, "new game clears incendiary");
        }

        private static bool Powered()
        {
            var gun = Weapon.CurrentWeapon;
            var hud = All<MainHudFormView>().Single();
            return Run.Growth.Equals(new RelayGrowth(0, 0, 0, RelaySkill.Core | RelaySkill.Power)) &&
                Player.Get<DamageReceiverComponent>().MaxHealth == 120 &&
                hud.TxtHealth.text.EndsWith("/120") && hud.TxtArmor.text.EndsWith("/100") &&
                Mathf.Abs(gun.Get<StatComponent>().GetValue("Damage") - gun.GetComponent<WeaponAssembly>().Damage * 1.4f) < .001f;
        }

        private static IEnumerator BarrierRun()
        {
            yield return ClearA();
            yield return Warp(22);
            yield return Press(Key.F);
            Click("SaveRelay");
            Click("ConfirmSave");
            Check(Run.Growth.Circular == 30 && Run.Growth.Pending == 0, "plain save credits all kills");
            yield return null;
            Click("Growth");
            Click("Core");
            Click("ConfirmPurchase");
            yield return null;
            Click("Power");
            Check(!GameObject.Find("ConfirmPurchase") && GameObject.Find("TxtHint").GetComponent<Text>().text.Contains("失落数据"),
                "power needs pickup");
            Click("Barrier");
            Click("ConfirmPurchase");
            yield return null;
            Click("Back");
            yield return null;
            Click("SaveRelay");
            Click("ConfirmSave");
            Check(Run.Growth.Equals(new RelayGrowth(0, 0, 0, RelaySkill.Core | RelaySkill.Barrier)) &&
                Player.Get<StatComponent>().GetValue("MaxShield") == 150 &&
                All<MainHudFormView>().Single().TxtArmor.text.EndsWith("150/150"), "barrier HUD and repeat save");
            yield return Press(Key.F);
            yield return null;
            Capture("Barrier");
            yield return Warp(27);
            Kill(Player);
            yield return null;
            yield return Reload(Key.Enter, 1, 30);
            Check(Player.Get<DamageReceiverComponent>().Health == 120 &&
                Player.Get<StatComponent>().GetValue("Shield") == 150, "barrier after death");
            yield return Press(Key.Escape);
            yield return Reload(Key.N, 1, 0);
            Check(Run.Growth.Equals(default(RelayGrowth)) && Player.Get<DamageReceiverComponent>().MaxHealth == 100 &&
                Player.Get<StatComponent>().GetValue("MaxShield") == 100, "new game resets growth");
            Debug.Log("[Smoke] BARRIER PASS");
            Application.Quit();
        }

        private static IEnumerator SaveAndQuit()
        {
            yield return Press(Key.F);
            var game = SystemRepository.Instance.GetSystem<IGameManagerSystem>();
            var mode = game.Mode;
            game.Mode &= ~RunningMode.SaveData;
            Check(!Run.Save(RelayRange.Entrance, out _), "disabled save rejected");
            game.Mode = mode;
            Click("SaveRelay");
            Click("ConfirmSave");
            Check(RelaySaveStore.Current.TryLoad(out var first, out _) && !first.AtStation &&
                first.World == RelayWorld.None && first.Points == 0, "entrance save");
            yield return Press(Key.F);
            yield return ClearA();
            yield return Warp(22);
            yield return Press(Key.Q);
            yield return new WaitForSeconds(.7f);
            yield return Press(Key.F);
            Check(Evo.CurrentEvolutionLevel == 2 && GameObject.Find("CollectData"), "station pickup available");
            Check(Run.Growth.Pending == 3 && Run.Growth.Circular == 0, "three unspent kills before settlement");
            Click("Growth");
            Click("Barrier");
            Check(!GameObject.Find("ConfirmPurchase") && GameObject.Find("TxtHint").GetComponent<Text>().text.Contains("先解锁"),
                "missing prerequisite");
            Click("Core");
            Click("Cancel");
            Check(Run.Growth.Pending == 3 && Player.Get<DamageReceiverComponent>().MaxHealth == 100, "cancel purchase");
            yield return null;
            Click("Back");
            yield return null;
            Click("CollectData");
            Check(Run.HasStationData && !Run.CollectStationData(), "unique pickup");
            yield return null;
            Click("Equipment");
            yield return null;
            Click("QuickReload");
            Click("Overdrive");
            Click("Apply");
            Click("Equipment");
            Click("QuickReload");
            yield return Press(Key.Escape);
            Click("SaveRelay");
            Click("Cancel");
            Check(RelaySaveStore.Current.TryLoad(out var previous, out _) && previous.Equals(first), "cancel keeps disk");
            yield return null;
            Click("Growth");
            yield return null;
            Capture("Growth");
            Click("Core");
            var path = System.IO.Path.Combine(Application.dataPath, "..", "SmokeData", "RelayRange", "checkpoint.sav");
            using (System.IO.File.OpenRead(path)) Click("ConfirmPurchase");
            Check(RelaySaveStore.Current.TryLoad(out previous, out _) && previous.Equals(first) &&
                Run.Growth.Equals(new RelayGrowth(3, 0, 1, RelaySkill.None)) &&
                Player.Get<DamageReceiverComponent>().MaxHealth == 100, "locked slot preserves pending, pickup, HP and disk");
            Click("Core");
            Click("ConfirmPurchase");
            Check(Run.Growth.Equals(new RelayGrowth(0, 20, 1, RelaySkill.Core)) &&
                Player.Get<DamageReceiverComponent>().MaxHealth == 120 && Evo.KillPoints == 30 &&
                RelaySaveStore.Current.TryLoad(out var checkpoint, out _) && checkpoint.Growth.Equals(Run.Growth),
                "retry buys core and preserves evolution");
            Check(!Run.Save(RelayRange.Station, out _, RelaySkill.Core), "duplicate purchase blocked");
            yield return null;
            Click("Power");
            yield return null;
            Capture("Purchase");
            Click("ConfirmPurchase");
            Check(Powered() && !Run.CollectStationData() && RelaySaveStore.Current.TryLoad(out checkpoint, out _) &&
                checkpoint.Growth.Equals(Run.Growth), "power spends both currencies once and persists");
            // Rows reactivated after the two-button preview need a canvas pass before raycasting.
            yield return null;
            Click("Back");
            yield return null;
            Click("SaveRelay");
            Click("ConfirmSave");
            yield return null;
            Capture("Saved");
            Check(RelaySaveStore.Current.TryLoad(out var saved, out _) && saved.AtStation &&
                saved.Level == 2 && saved.Kills == 3 && saved.Points == 30 &&
                saved.Modules == (GunModule.QuickReload | GunModule.Overdrive) &&
                saved.Has(RelayWorld.StationData) && saved.Growth.Equals(Run.Growth) && Powered(), "repeat save keeps rifle, skills and confirmed modules");
            Click("Equipment");
            Click("Overdrive");
            Click("Apply");
            yield return Press(Key.F);
            yield return Warp(27);
            Check(Enemies.Length == 5 && !Run.Save(RelayRange.Station, out _), "combat save rejected");
            foreach (var target in Enemies.Take(2)) Kill(target);
            Check(Run.Growth.Pending == 2 && Evo.KillPoints == 50, "two new pending kills");
            Kill(Player);
            yield return null;
            yield return Reload(Key.Enter, 2, 30);
            Check(Kit.Modules == GunModule.QuickReload && Run.HasStationData, "retry uses unsaved loadout and world");
            Check(Powered(), "death rolls back B rewards and rebuilds skills");
            yield return Press(Key.Escape);
            yield return Press(Key.X);
            Debug.Log("[Smoke] WRITE PASS");
            Click("ConfirmQuit");
        }

        private static IEnumerator ContinueRun()
        {
            var button = GameObject.Find("BtnRelayContinue").GetComponent<Button>();
            Check(button.interactable, "continue enabled after process restart");
            button.onClick.Invoke();
            yield return new WaitUntil(() => Run);
            yield return new WaitForSecondsRealtime(.6f);
            var gun = Weapon.CurrentWeapon;
            Check(Powered(), "process restart restores paid skills with zero balance");
            Check(Mathf.Abs(Run.transform.position.z - 22) < .5f && !Gate && Enemies.Length == 0 &&
                Evo.KillPoints == 30 && Evo.CurrentEvolutionLevel == 2 && gun.name == "Weapon_Rifle" &&
                Kit.Modules == (GunModule.QuickReload | GunModule.Overdrive) && Kit.Stacks == 0 &&
                Mathf.Abs(gun.Get<StatComponent>().GetValue("ReloadTime") - gun.GetComponent<WeaponAssembly>().ReloadTime * .7f) < .001f &&
                Ability.CapturedCount == 0 && All<PlayerInput>().Length == 1 && All<MainHudFormView>().Length == 1,
                "disk restores station, cleared A, rifle, 30 points and one reload modifier");
            yield return Press(Key.F);
            Check(Run.HasStationData && !GameObject.Find("CollectData"), "pickup remains collected");
            Click("Travel");
            Click("Travel0");
            yield return new WaitForSecondsRealtime(.2f);
            yield return Press(Key.F);
            Click("SaveRelay");
            Click("ConfirmSave");
            Click("Pause");
            yield return null;
            Click("Title");
            yield return new WaitUntil(() => GameObject.Find("BtnRelayContinue"));
            yield return new WaitForSecondsRealtime(.4f);
            GameObject.Find("BtnRelayContinue").GetComponent<Button>().onClick.Invoke();
            yield return new WaitUntil(() => Run);
            yield return new WaitForSecondsRealtime(.5f);
            Check(Mathf.Abs(Run.transform.position.z + 2) < .5f && Run.HasStationData && !Gate &&
                Evo.KillPoints == 30 && Evo.CurrentEvolutionLevel == 2, "entrance with cleared A and rifle");
            Check(Powered(), "entrance save cannot mint or reapply rewards");
            yield return Press(Key.F);
            Click("Travel");
            Click("Travel1");
            yield return new WaitForSecondsRealtime(.2f);
            yield return Warp(8);
            Check(Enemies.Length == 0 && !Gate, "restored station travel and no A respawn");
            yield return Warp(27);
            Check(Enemies.Length == 5, "fresh B after continue");
            foreach (var enemy in Enemies) Kill(enemy);
            yield return Press(Key.Q);
            yield return new WaitForSeconds(.7f);
            Check(Evo.CurrentEvolutionLevel == 3 && Run.Growth.Pending == 5 &&
                Mathf.Abs(Weapon.CurrentWeapon.Get<StatComponent>().GetValue("Damage") -
                    Weapon.CurrentWeapon.GetComponent<WeaponAssembly>().Damage * 1.4f) < .001f, "power follows minigun");
            // Exercise the title's bad-file path only against this smoke player's private slot.
            var path = System.IO.Path.Combine(Application.dataPath, "..", "SmokeData", "RelayRange", "checkpoint.sav");
            var valid = System.IO.File.ReadAllBytes(path);
            try
            {
                System.IO.File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
                yield return Press(Key.Escape);
                yield return Press(Key.T);
                yield return new WaitUntil(() => GameObject.Find("BtnRelayContinue"));
                yield return new WaitForSecondsRealtime(.4f);
                var invalid = GameObject.Find("BtnRelayContinue").GetComponent<Button>();
                Check(!invalid.interactable && invalid.GetComponentInChildren<Text>().text.Contains("损坏") &&
                    GameObject.Find("BtnRelay").GetComponent<Button>().interactable, "bad save message and new game still available");
                Capture("InvalidSave");
            }
            finally { System.IO.File.WriteAllBytes(path, valid); }
            Debug.Log("[Smoke] READ PASS");
            Application.Quit();
        }

        private static IEnumerator CheckShell(int damage)
        {
            var bullets = (BulletSystem)SystemRepository.Instance.GetSystem<IBulletSystem>();
            var shots = new System.Collections.Generic.List<BulletFireParams>();
            var gun = Weapon.CurrentWeapon;
            var stats = gun.Get<StatComponent>();
            var axis = gun.GetComponent<WeaponAssembly>().BulletSpawnPoint.forward;
            float before = stats.GetValue("AmmoCount");
            bullets.Fired += shots.Add;
            Fire(true);
            yield return new WaitForSeconds(.75f);
            Fire(false);
            yield return null;
            bullets.Fired -= shots.Add;
            Check(stats.GetValue("AmmoCount") == before - 1 && shots.Count == 8 &&
                shots.All(s => s.FinalDamage == damage && s.Source == Player.gameObject) &&
                shots.All(s => Vector3.Angle(axis, s.Direction) <= 3.01f) &&
                shots.Any(s => Vector3.Angle(axis, s.Direction) > .01f),
                $"held click spends one shell, choke cone <= 3 deg, 8 x {damage} = {shots.Sum(s => s.FinalDamage)}");
        }

        private static IEnumerator ShotgunRun()
        {
            yield return ClearA();
            yield return Warp(22);
            yield return Press(Key.F);
            Capture("M5Station");
            Check(!Run.SelectSecond(WeaponId.Shotgun, out _) && Evo.SecondWeapon == WeaponId.Rifle, "blueprint gate");
            Click("Armory");
            Click("Blueprints");
            Check(Run.HasBlueprints && !Run.CollectBlueprints(), "one blueprint pickup");
            Click("ChooseShotgun");
            yield return null;
            Capture("M5Armory");
            yield return Press(Key.Escape);
            Check(Evo.NextStage.weaponId == WeaponId.Rifle, "cancel next gun");
            Click("Armory");
            Click("ChooseShotgun");
            Click("ApplyGun");
            Check(Evo.NextStage.weaponId == WeaponId.Shotgun && Weapon.CurrentWeapon.name == "Weapon_Pistol",
                "pistol retained before Q");
            yield return null;
            Click("Equipment");
            yield return null;
            Click("QuickReload");
            Click("Choke");
            Click("Apply");
            Check(Kit.Modules == GunModule.None && GameObject.Find("Apply"), "slot conflict blocked under budget");
            Click("QuickReload");
            Click("ShieldAmp");
            yield return null;
            Capture("M5Equipment");
            Click("Apply");
            Click("Armory");
            Click("ChooseRifle");
            Click("ApplyGun");
            Check(GameObject.Find("ApplyGun") && Evo.SecondWeapon == WeaponId.Shotgun, "incompatible rifle rejected");
            yield return Press(Key.Escape);
            Click("CollectData");
            Click("Growth");
            Click("Core");
            Click("ConfirmPurchase");
            yield return null;
            Click("Power");
            Click("ConfirmPurchase");
            Check(RelaySaveStore.Current.TryLoad(out var saved, out _) && saved.Level == 1 &&
                saved.SecondWeapon == WeaponId.Shotgun && saved.Modules == (GunModule.Choke | GunModule.ShieldAmp),
                "purchase saved future shotgun");
            yield return Press(Key.F);
            Check(All<MainHudFormView>().Single().TxtKillPoints.text.Contains("霰弹"), "next gun HUD");
            yield return Press(Key.Q);
            yield return new WaitForSeconds(.6f);
            Check(Weapon.CurrentWeapon.name == "Weapon_Shotgun" && Evo.CurrentEvolutionLevel == 2 &&
                Weapon.CurrentWeapon.Get<StatComponent>().GetValue("AmmoCount") == 6, "Q selects loaded shotgun");
            Capture("M5Shotgun");
            yield return CheckShell(42);
            Player.Get<StatComponent>().SetBase("Shield", 95);
            yield return CheckShell(28);
            yield return Press(Key.F);
            Click("Equipment");
            Click("Choke");
            Click("Apply");
            // Simulate an incomplete cached prefab only inside the isolated smoke player.
            var previous = Weapon.CurrentWeapon;
            var rifle = Yueyn.Resource.CResourceManager.Instance.LoadForScene<GameObject>(
                GenBall.BattleSystem.Weapons.Factory.WeaponEntityFactory.PrefabPath(WeaponId.Rifle)).GetComponent<WeaponAssembly>();
            var muzzle = rifle.BulletSpawnPoint;
            try
            {
                rifle.BulletSpawnPoint = null;
                Check(!Run.SelectSecond(WeaponId.Rifle, out string reason) && reason.Contains("资源") &&
                    Evo.SecondWeapon == WeaponId.Shotgun && Weapon.CurrentWeapon == previous &&
                    previous.Get<StatComponent>().GetValue("AmmoCount") == 4 && Kit.Modules == GunModule.ShieldAmp,
                    "missing muzzle preserves shotgun, ammo, preset and modifiers");
            }
            finally { rifle.BulletSpawnPoint = muzzle; }
            Click("Armory");
            Click("ChooseRifle");
            Click("ApplyGun");
            Check(Weapon.CurrentWeapon.name == "Weapon_Rifle" && Evo.CurrentEvolutionLevel == 2 &&
                Evo.KillPoints == 30 && Powered(), "same-stage rifle keeps power and points");
            Click("Armory");
            Click("ChooseShotgun");
            Click("ApplyGun");
            yield return null;
            Click("Equipment");
            Click("Choke");
            Click("Apply");
            Click("SaveRelay");
            Click("ConfirmSave");
            Check(Weapon.CurrentWeapon.name == "Weapon_Shotgun" && RelaySaveStore.Current.TryLoad(out saved, out _) &&
                saved.Level == 2 && saved.SecondWeapon == WeaponId.Shotgun, "same-stage shotgun saved");
            yield return Press(Key.F);
            yield return Warp(27);
            Kill(Player);
            yield return null;
            yield return Reload(Key.Enter, 2, 30);
            Check(Run.HasBlueprints && Kit.Has(GunModule.Choke) && Kit.Amplified &&
                Weapon.CurrentWeapon.name == "Weapon_Shotgun", "retry restores shotgun and blueprints");
            yield return CheckShell(42);
            Debug.Log("[Smoke] SHOTGUN PASS");
            Application.Quit();
        }

        private static IEnumerator ReadGear(bool legacy)
        {
            var button = GameObject.Find("BtnRelayContinue").GetComponent<Button>();
            Check(button.interactable, "continue enabled for gear");
            button.onClick.Invoke();
            yield return new WaitUntil(() => Run);
            yield return new WaitForSecondsRealtime(.6f);
            if (legacy)
            {
                Check(Evo.SecondWeapon == WeaponId.Rifle && !Run.HasBlueprints &&
                    Evo.KillPoints == 30 && Run.Growth.Has(RelaySkill.Barrier) &&
                    Player.Get<StatComponent>().GetValue("MaxShield") == 150, "M4 barrier slot migrated");
                yield return Press(Key.Q);
                yield return new WaitForSeconds(.6f);
                Check(Weapon.CurrentWeapon.name == "Weapon_Rifle", "V2 default rifle");
                Debug.Log("[Smoke] LEGACY PASS");
            }
            else
            {
                Check(Run.HasBlueprints && Evo.SecondWeapon == WeaponId.Shotgun &&
                    Weapon.CurrentWeapon.name == "Weapon_Shotgun" && Kit.Has(GunModule.Choke) &&
                    Kit.Amplified && Evo.KillPoints == 30, "restart restores shotgun and full shield");
                yield return CheckShell(42);
                yield return Finish(true);
                Check(Weapon.CurrentWeapon.name == "Weapon_PulseCannon", "shotgun evolves to cannon");
                yield return Reload(Key.N, 1, 0);
                Check(Evo.SecondWeapon == WeaponId.Rifle && !Run.HasBlueprints && Kit.Modules == GunModule.None,
                    "new run clears blueprints and preset");
                Debug.Log("[Smoke] GEAR PASS");
            }
            Application.Quit();
        }

        private static IEnumerator Primary()
        {
            Fire(true);
            yield return null;
            Fire(false);
            yield return new WaitForSeconds(.09f);
        }

        private static BattleEntity Orb(OrbisKind kind) => Enemies.Single(e => e.Get<OrbisControl>().Kind == kind);

        private static IEnumerator MixedRun()
        {
            yield return ClearA();
            yield return Warp(22);
            yield return Warp(27);
            var bomb = Orb(OrbisKind.Bomber);
            foreach (var e in Enemies.Where(e => e != bomb)) Kill(e);
            PlaceOrb(bomb, 2);
            yield return new WaitUntil(() => bomb.Get<OrbisAttack>().Warning);
            yield return new WaitForSeconds(.45f);
            Check(Status.Contains("自爆锁定"), "blast warning in HUD");
            Capture("M6Bomb");
            yield return Press(Key.Tab);
            yield return new WaitForSeconds(.28f);
            yield return Absorb();
            yield return new WaitForSeconds(1.5f);
            var stats = Player.Get<StatComponent>();
            Check(bomb && !bomb.gameObject.activeSelf && !bomb.Get<OrbisAttack>().IsAttacking &&
                stats.GetValue("Shield") == 100 && Evo.KillPoints == 70, "storage defuses countdown without clearing");
            yield return Press(Key.Tab);
            yield return new WaitUntil(() => !bomb);
            Check(stats.GetValue("Shield") == 60 && Evo.KillPoints == 70 && Run.Growth.Pending == 7,
                "detonation hits once and clears without credit");
            yield return new WaitUntil(() => Enemies.Length == 6);
            Capture("M6Mixed");
            var acid = Orb(OrbisKind.Acid);
            var eater = Orb(OrbisKind.Devourer);
            bomb = Orb(OrbisKind.Bomber);
            foreach (var e in Enemies.Where(e => e != bomb && e != acid && e != eater)) Kill(e);
            PlaceOrb(acid, 7, 2);
            PlaceOrb(eater, 6, -3);
            PlaceOrb(bomb, 2);
            yield return new WaitUntil(() => bomb.Get<OrbisAttack>().Warning);
            yield return new WaitForSeconds(1.1f);
            Kill(bomb);
            bomb.Get<OrbisAttack>().LogicUpdate(1f);
            Kill(bomb);
            yield return new WaitUntil(() => All<AcidPool>().Any(a => a.Landed));
            yield return null;
            Check(Evo.KillPoints == 110 && Run.Growth.Pending == 11 && stats.GetValue("Shield") < 60 &&
                stats.GetValue("Shield") >= 36, "lethal interruption credits once, acid ticks on ground");
            Capture("M6Acid");
            Kill(acid);
            PlaceOrb(eater, 2);
            var restraint = Player.Get<PlayerRestraint>();
            yield return new WaitUntil(() => restraint.Held);
            Check(Player.Get<PlayerDecisionLayer>().IsInputLocked, "bite controls input");
            yield return new WaitForSeconds(.13f);
            Capture("M6Bite");
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(1);
            Check(restraint.Held && Pause.StackDepth == 1, "pause freezes bite");
            yield return Press(Key.Escape);
            Check(restraint.Held && Player.Get<PlayerDecisionLayer>().IsInputLocked, "resume preserves bite lock");
            var stored = new OrbCaptureData(eater);
            Check(!restraint.Forced && !Player.Get<PlayerDecisionLayer>().IsInputLocked, "capturing predator releases control");
            stored.Release();
            yield return new WaitUntil(() => restraint.Held);
            Kill(Player);
            Check(!restraint.Forced, "death in bite releases player");
            yield return null;
            yield return Reload(Key.Enter, 1, 30);
            Check(All<AcidPool>().Length == 0 && !Player.Get<PlayerRestraint>().Forced, "clean retry after bite");

            yield return Warp(27);
            bomb = Orb(OrbisKind.Bomber);
            var light = Enemies.First(e => e != bomb);
            foreach (var e in Enemies.Where(e => e != light && e != bomb)) Kill(e);
            PlaceOrb(bomb, 7, 4);
            PlaceOrb(light, 6);
            yield return Press(Key.Digit2);
            yield return new WaitForSeconds(.35f);
            Check(Ability.ActiveWeaponId == AbilityWeaponId.Grapple, "equip grapple");
            yield return Primary();
            Capture("M6Link");
            light.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeRotation;
            yield return Primary();
            yield return new WaitForSeconds(.62f);
            Check(light && light.transform.position.z < 30 && !light.Get<OrbisControl>().Controlled &&
                Ability.GetCooldownRemaining(AbilityWeaponId.Grapple) > 0, "pull light orb then release");
            PlaceOrb(light, 4);
            yield return Press(Key.Digit3);
            yield return new WaitForSeconds(.32f);
            yield return Primary();
            Check(Ability.ActiveWeaponId == AbilityWeaponId.Path && light.Get<OrbisControl>().State == OrbState.Channel,
                "channel takes orb during grapple cooldown");
            Capture("M6Path");
            light.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeRotation;
            yield return new WaitForSeconds(.25f);
            Check(light.transform.position.z > 32, "channel moves orb forward");
            yield return Press(Key.Tab);
            yield return new WaitForSeconds(.32f);
            Check(!light.Get<OrbisControl>().Controlled && Ability.GetCooldownRemaining(AbilityWeaponId.Path) > 0 &&
                Ability.GetCooldownRemaining(AbilityWeaponId.Grapple) > 0, "cancel releases channel with independent cooldowns");
            Kill(light);
            PlaceOrb(bomb, 2);
            yield return new WaitUntil(() => bomb.Get<OrbisAttack>().Warning);
            yield return Warp(22);
            bomb.Get<OrbisAttack>().LogicUpdate(2f);
            Kill(bomb);
            Check(Player.Get<StatComponent>().GetValue("Shield") == 100 && Evo.KillPoints == 70,
                "outside blast safe, late lethal hit in same frame grants no credit");
            yield return new WaitUntil(() => Enemies.Length == 6);
            eater = Orb(OrbisKind.Devourer);
            foreach (var e in Enemies.Where(e => e != eater)) Kill(e);
            PlaceOrb(eater, 7);
            yield return new WaitUntil(() => Ability.GetCooldownRemaining(AbilityWeaponId.Grapple) == 0);
            yield return Press(Key.Digit2);
            yield return new WaitForSeconds(.35f);
            Check(Ability.ActiveWeaponId == AbilityWeaponId.Grapple, "grapple available again in combat");
            yield return Primary();
            Check(Ability.AbilityHint.Contains("牵引自身"), "devourer is heavy");
            yield return Primary();
            yield return new WaitForSeconds(.65f);
            Check(Player.transform.position.z > 25 && !Player.Get<PlayerDecisionLayer>().BeingPulled, $"heavy pulls player then releases at {Player.transform.position}");
            restraint = Player.Get<PlayerRestraint>();
            yield return new WaitUntil(() => restraint.Held);
            float before = Player.transform.position.z;
            yield return new WaitUntil(() => !restraint.Forced);
            Check(Player.transform.position.z < before - .5f && !Player.Get<PlayerDecisionLayer>().IsInputLocked,
                "predator ejects then restores movement");
            Kill(eater);
            yield return null;
            Check(Pause.StackDepth == 0 && Evo.KillPoints == 130 && Ability.GetCooldownRemaining(AbilityWeaponId.Grapple) == 0,
                "mixed clear with one self kill resets cooldown");
            yield return Warp(46);
            yield return PullLever();
            yield return Reload(Key.Enter, 1, 0);
            yield return Press(Key.Tab);
            yield return new WaitForSeconds(.32f);
            yield return Press(Key.Digit3);
            yield return new WaitForSeconds(.5f);
            Check(Ability.ActiveWeaponId == AbilityWeaponId.Path && !Ability.IsSwitching, "direct ability switch");
            yield return Primary();
            yield return Press(Key.Digit2);
            yield return new WaitForSeconds(.5f);
            Check(Ability.ActiveWeaponId == AbilityWeaponId.Grapple && Player.Get<PlayerDecisionLayer>().Path == null,
                "switch cancels path");
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = Player.transform.position + Vector3.forward * 4;
            wall.transform.localScale = new Vector3(4, 5, .5f);
            Physics.SyncTransforms();
            yield return Primary();
            yield return Primary();
            yield return new WaitForSeconds(.6f);
            Check(Player.transform.position.z > -.9f && Player.transform.position.z < 1.5f &&
                !Player.Get<PlayerDecisionLayer>().BeingPulled && !Ability.IsAnyActive, "wall tether stops short and returns gun");
            Destroy(wall);
            Debug.Log("[Smoke] MIXED PASS");
            Application.Quit();
        }

        private static IEnumerator PulseLane(int before)
        {
            var blue = Enemies.Where(e => e.Get<OrbisControl>().Kind == OrbisKind.Blue).ToArray();
            PlaceOrb(blue[0], 3);
            PlaceOrb(blue[1], 7, 1.6f);
            PlaceOrb(blue[2], 7, -1.6f);
            PlaceOrb(blue[3], 7, 4);
            PlaceOrb(Orb(OrbisKind.Bomber), 8, -5);
            yield return Press(Key.Tab);
            yield return new WaitForSeconds(.35f);
            yield return Absorb();
            Check(Ability.CapturedCount == 1 && !blue[0].gameObject.activeSelf, "blue round captured");
            Capture("M7Ring");
            yield return Primary();
            yield return new WaitForSeconds(.22f);
            Check(Enemies.Length == 3 && !blue[1] && !blue[2] && blue[0].gameObject.activeSelf && blue[3] &&
                Evo.KillPoints == before + 20 && Run.Growth.Pending == before / 10 + 2, "pulse hits two in lane, spares flank and returns projectile");
            Capture("M7Pulse");
        }

        private static IEnumerator CircuitRun()
        {
            yield return ClearA();
            yield return Warp(22);
            yield return Warp(27);
            yield return PulseLane(30);
            yield return Warp(46);
            yield return Press(Key.F);
            Check(Status.Contains("锁定") && !Pause.IsLogicPaused, "early lever stays locked");
            foreach (var enemy in Enemies) Kill(enemy);
            yield return Press(Key.F);
            Check(!Pause.IsLogicPaused && Status.Contains("下一波"), "no lever between waves");
            yield return Warp(27);
            yield return new WaitUntil(() => Enemies.Length == 6);
            var acid = Orb(OrbisKind.Acid);
            foreach (var enemy in Enemies.Where(e => e != acid)) Kill(enemy);
            yield return Warp(40.8f);
            // The acid spawn is already in range of the shutter. Leave its physics and AI live.
            // A camera-relative placement immediately after a warp can freeze it outside attack range.
            yield return new WaitForFixedUpdate();
            var attack = acid.Get<OrbisAttack>();
            var detector = acid.Get<EnemyDecisionLayer>().Detect;
            var deadline = Time.realtimeSinceStartup + 8;
            Check(GameObject.Find("Acid shutter"), $"shutter initially solid player={Player.transform.position} camera={Camera.main.transform.position} acid={acid.transform.position}");
            yield return new WaitUntil(() => attack.Warning || Time.realtimeSinceStartup >= deadline);
            Check(attack.Warning, $"acid warning target={detector.HasTarget} range={detector.TargetDistance} attacking={attack.IsAttacking}");
            yield return new WaitForSeconds(.4f);
            Capture("M7Acid");
            deadline = Time.realtimeSinceStartup + 5;
            yield return new WaitUntil(() => All<AcidPool>().Any(a => a.Landed) || Time.realtimeSinceStartup >= deadline);
            Check(!GameObject.Find("Acid shutter") && Evo.KillPoints == 130, "acid dissolves gate without completing encounter");
            Kill(acid);
            yield return Warp(22);
            yield return Press(Key.F);
            yield return Warp(27);
            Check(!Pause.IsLogicPaused && !GameObject.Find("Acid shutter") && Enemies.Length == 0 &&
                Run.Growth.Pending == 14 && Status.Contains("捷径"), "backtrack preserves shortcut and reward, no station commit or respawn");
            Kill(Player);
            yield return null;
            yield return Reload(Key.Enter, 1, 30);
            Check(GameObject.Find("Acid shutter") && !GameObject.Find("Power") && All<AcidPool>().Length == 0 &&
                Run.Growth.Pending == 3, "post-clear death resets shutter, lever and income");
            yield return Warp(27);
            foreach (var enemy in Enemies) Kill(enemy);
            yield return new WaitUntil(() => Enemies.Length == 6);
            acid = Orb(OrbisKind.Acid);
            foreach (var enemy in Enemies.Where(e => e != acid)) Kill(enemy);
            yield return Warp(34);
            PlaceOrb(acid, 3);
            yield return Press(Key.Tab);
            yield return new WaitForSeconds(.35f);
            yield return Absorb();
            Check(Ability.CapturedCount == 1 && GameObject.Find("Acid shutter"), "last acid captured, shutter closed");
            yield return Primary();
            yield return new WaitForSeconds(.5f);
            Check(!GameObject.Find("Acid shutter") && acid.gameObject.activeSelf && !GameObject.Find("Power") &&
                Evo.KillPoints == 130, "acid projectile opens shortcut and returns last enemy alive");
            Kill(acid);
            yield return null;
            yield return new WaitForSeconds(.55f);
            Capture("M7Shortcut");
            yield return WalkTo(45.8f);
            yield return PullLever();
            yield return Press(Key.T);
            yield return new WaitUntil(() => GameObject.Find("BtnRelay"));
            Check(!Run && Pause.StackDepth == 0 && !GameObject.Find("Discharge"), "result returns to title without circuit");
            Debug.Log("[Smoke] CIRCUIT PASS");
            Application.Quit();
        }

        private static IEnumerator Sunrise(string mode)
        {
            bool resume = mode == "-sunRead", gear = mode == "-sunGear", circuit = mode == "-sunCircuit";
            Click(resume ? "BtnSunriseContinue" : "BtnSunrise");
            yield return new WaitUntil(() => Run);
            yield return new WaitForSecondsRealtime(.5f);
            var range = FindAnyObjectByType<RelayRange>();
            Check(Run.Title == "假日出" && range.Approach.Length == 2, "sunrise route loaded");
            if (!resume)
            {
                Check(Status.Contains("苏醒舱") && range.Gates.All(g => g.activeSelf), "wake with both gates locked");
                Capture("M8Start");
                if (gear)
                {
                    yield return Press(Key.F);
                    Click("Equipment");
                    yield return null;
                    Click("QuickReload");
                    Click("Apply");
                    yield return Press(Key.F);
                }
                yield return WalkTo(range.Approach[0].zone.min.z + .5f);
                Check(Enemies.Length == 1 && Status.Contains("采光井"), "shaft first wave");
                yield return ShootUntil(30);
                Check(!range.Gates[0].activeSelf && Gate, "only shaft opens");
                if (gear)
                {
                    yield return Press(Key.Q);
                    yield return new WaitForSeconds(.6f);
                    Check(Evo.CurrentEvolutionLevel == 2 && Kit.Has(GunModule.QuickReload), "equipped rifle");
                }
                yield return WalkTo(2.5f);
                Check(Enemies.Length == 2 && Status.Contains("输送廊"), "corridor first wave");
                Capture("M8Corridor");
                if (circuit)
                {
                    Kill(Enemies.First());
                    Kill(Player);
                    yield return null;
                    var previous = Run;
                    yield return Press(Key.Enter);
                    yield return new WaitUntil(() => Run && Run != previous);
                    yield return new WaitForSecondsRealtime(.4f);
                    range = FindAnyObjectByType<RelayRange>();
                    Check(!range.Gates[0].activeSelf && Gate && Evo.KillPoints == 30 && Run.Growth.Pending == 3,
                        "retry preserves only cleared shaft");
                    yield return WalkTo(2.5f);
                }
                yield return ShootUntil(80);
                Check(!Gate && Run.Growth.Pending == 8, "corridor opens after five more kills");
                if (gear)
                {
                    yield return Press(Key.Q);
                    yield return new WaitForSeconds(.6f);
                    Check(Evo.CurrentStage.weaponId == WeaponId.PulseCannon, "cannon before station");
                    Player.Get<StatComponent>().SetBase("CurrentHealth", 65);
                    Player.Get<StatComponent>().SetBase("Shield", 0);
                    Weapon.CurrentWeapon.Get<StatComponent>().SetBase("AmmoCount", 1);
                }
                yield return WalkTo(21.5f);
                var ammo = Weapon.CurrentWeapon.Get<WeaponMagazineExecutor>().GetDisplayInfo();
                var stats = Player.Get<StatComponent>();
                Check(Status.Contains("检修平台") && ammo.CurrentValue == ammo.MaxValue &&
                    stats.GetValue("CurrentHealth") == stats.GetValue("MaxHealth") &&
                    stats.GetValue("Shield") == stats.GetValue("MaxShield"), "station replenished");
                if (gear)
                {
                    yield return Press(Key.F);
                    Click("CollectData");
                    yield return null;
                    Click("Growth");
                    Click("Core");
                    Click("ConfirmPurchase");
                    yield return null;
                    Check(RelaySaveStore.For(RelayRoute.Sunrise).TryLoad(out var saved, out _) && saved.AtStation &&
                        saved.Completed == 2 && saved.Level == 3 && saved.Growth.Has(RelaySkill.Core), "station purchase saved");
                    yield return Press(Key.Escape);
                    yield return Press(Key.F);
                }
            }
            else
            {
                Check(range.Gates.All(g => !g.activeSelf) && Run.Growth.Has(RelaySkill.Core) && Kit.Has(GunModule.QuickReload)
                    && Evo.CurrentStage.weaponId == WeaponId.PulseCannon && Evo.KillPoints == 80, "cold continue with cannon and skills");
                yield return Press(Key.F);
                Click("Travel");
                Click("Travel0");
                yield return new WaitForSecondsRealtime(.2f);
                Check(Status.Contains("苏醒舱") && Enemies.Length == 0, "travel to shifted entrance");
                yield return Press(Key.F);
                Click("Travel");
                Click("Travel1");
                yield return new WaitForSecondsRealtime(.2f);
                yield return WalkTo(27);
                Kill(Enemies.First());
                Kill(Player);
                yield return null;
                yield return Reload(Key.Enter, 3, 80);
                Check(Run.Growth.Pending == 0 && Run.Growth.Has(RelaySkill.Core), "retry discards final wave income");
            }

            yield return WalkTo(26.5f);
            Check(Enemies.Length == 5 && Status.Contains("灯塔基座"), "lighthouse encounter");
            if (circuit)
            {
                yield return Warp(27);
                yield return PulseLane(80);
                if (Ability.IsAnyActive) yield return Press(Key.Tab);
                yield return new WaitForSeconds(.45f);
            }
            yield return ShootUntil(190);
            Check(Status.Contains("绕行") && Evo.CurrentEvolutionLevel == (gear || resume ? 3 : 1), "manual lever required");
            yield return WalkTo(38);
            yield return Strafe(Key.D, 6.2f);
            yield return WalkTo(45.8f);
            yield return Strafe(Key.A, .4f);
            yield return PullLever();
            if (circuit)
            {
                var old = Run;
                yield return Press(Key.Enter);
                yield return new WaitUntil(() => Run && Run != old);
                yield return new WaitForSecondsRealtime(.4f);
                Check(Status.Contains("苏醒舱") && Evo.KillPoints == 0 && Gate, "replay starts fresh sunrise");
                yield return Press(Key.Escape);
            }
            yield return Press(Key.T);
            yield return new WaitUntil(() => GameObject.Find("BtnSunrise"));
            Check(!Run && Pause.StackDepth == 0 && GameObject.Find("BtnRelay"), "clean title with both modes");
            Debug.Log("[Smoke] " + mode + " PASS");
            Application.Quit();
        }

        private IEnumerator Start()
        {
            Application.targetFrameRate = 60;
            if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            yield return new WaitUntil(() => GameObject.Find("BtnRelay"));
            yield return new WaitForSecondsRealtime(.5f);
            Capture("Title");
            yield return null;
            var args = System.Environment.GetCommandLineArgs();
            var sunrise = args.FirstOrDefault(a => a.StartsWith("-sun"));
            if (sunrise != null)
            {
                yield return Sunrise(sunrise);
                yield break;
            }
            if (args.Contains("-relayLegacy") || args.Contains("-relayGear"))
            {
                yield return ReadGear(args.Contains("-relayLegacy"));
                yield break;
            }
            if (args.Contains("-relayRead"))
            {
                yield return ContinueRun();
                yield break;
            }
            GameObject.Find("BtnRelay").GetComponent<Button>().onClick.Invoke();
            yield return new WaitUntil(() => Run);
            yield return new WaitForSecondsRealtime(.6f);
            Check(Gate && Enemies.Length == 0 && Evo.KillPoints == 0 && Run.transform.position.y > .6f, "entry");
            if (args.Contains("-relayCircuit"))
            {
                yield return CircuitRun();
                yield break;
            }
            if (args.Contains("-relayMixed"))
            {
                yield return MixedRun();
                yield break;
            }
            if (args.Contains("-relayShotgun"))
            {
                yield return ShotgunRun();
                yield break;
            }
            if (args.Contains("-relayWrite"))
            {
                yield return SaveAndQuit();
                yield break;
            }
            if (args.Contains("-relayBarrier"))
            {
                yield return BarrierRun();
                yield break;
            }
            yield return CombatRules();
            yield return StackGun();
            yield return Press(Key.F);
            Click("Travel");
            Check(!GameObject.Find("Travel1"), "station locked before visit");
            yield return Press(Key.Escape);
            yield return Press(Key.F);
            Fire(true);
            yield return new WaitForSeconds(.15f);
            Fire(false);
            yield return Press(Key.R);
            Check(Weapon.IsReloading, "reload");
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(2f);
            Capture("Pause");
            yield return Press(Key.X);
            Check(GameObject.Find("ConfirmQuit") && Pause.StackDepth == 1, "exit prompt");
            yield return Press(Key.Escape);
            Check(Weapon.IsReloading && Time.timeScale == 0 && Pause.StackDepth == 1, "paused mid reload");
            yield return Press(Key.Escape);
            yield return new WaitForSeconds(2f);
            Check(!Weapon.IsReloading && Pause.StackDepth == 0, "reload resumed");
            yield return Warp(3, -8);
            yield return Reload(Key.Enter, 1, 0);
            yield return WalkTo(2.5f);
            yield return ShootUntil(10);
            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstacle.transform.position = FindAnyObjectByType<RelayRange>().a.Slot(1, Run.transform.position);
            yield return new WaitForSecondsRealtime(2.2f);
            Check(Pause.StackDepth == 1 && Enemies.Length == 0 && Gate && Status.Contains("阻挡"), "partial wave rollback");
            yield return Reload(Key.Enter, 1, 0);
            yield return ClearA();
            yield return Warp(22);
            yield return Press(Key.F);
            Check(Pause.StackDepth == 1 && GameObject.Find("Equipment"), "station inspect");
            Capture("Station");
            yield return Station();
            yield return Press(Key.Q);
            yield return new WaitForSeconds(.6f);
            Check(Evo.CurrentEvolutionLevel == 2, "rifle");
            var rifle = Weapon.CurrentWeapon;
            Check(Mathf.Abs(rifle.Get<StatComponent>().GetValue("ReloadTime") - rifle.GetComponent<WeaponAssembly>().ReloadTime * .7f) < .001f,
                "reload modifier applied after evolution");
            for (int i = 1; i <= 3; i++)
            {
                yield return Warp(8);
                Check(!Gate && Enemies.Length == 0, "A stays clear");
                yield return Warp(27);
                yield return Warp(22);
                yield return Warp(27);
                Check(Enemies.Length == 5, $"B attempt {i}");
                foreach (var enemy in Enemies.Take(2)) Kill(enemy);
                Check(Evo.KillPoints == 50 && Kit.Stacks == 2, "two kills, two speed stacks");
                Fire(true);
                yield return new WaitForSeconds(.1f);
                Check(Weapon.IsAttacking, "holding fire");
                Kill(Player);
                yield return null;
                Check(Pause.StackDepth == 1 && !Weapon.IsAttacking && Status.Contains("检修站"), "death lock");
                yield return Reload(Key.Enter, 2, 30);
                Check(Kit.Has(GunModule.QuickReload) && Kit.Stacks == 0 && Kit.Has(GunModule.Overdrive), "retry retained modules only");
                Check(Run.Growth.Pending == 3 && Run.Growth.Circular == 0, "unsaved retry keeps A income pending");
                var ammo = Weapon.CurrentWeapon.Get<WeaponMagazineExecutor>().GetDisplayInfo();
                Check(!Weapon.IsAttacking && ammo.CurrentValue == ammo.MaxValue, "no held fire on respawn");
                Fire(false);
                yield return null;
            }
            yield return Finish(true);
            yield return Reload(Key.Enter, 1, 0);
            yield return WalkTo(2.5f);
            yield return ShootUntil(30);
            yield return Press(Key.R);
            yield return WalkTo(21.5f);
            Check(!Gate && Status.Contains("重试点"), "walk through gate to station");
            yield return Finish(false);
            yield return null;
            Capture("Result");
            yield return null;
            yield return Reload(Key.N, 1, 0);
            yield return Press(Key.Escape);
            yield return Press(Key.T);
            yield return new WaitUntil(() => GameObject.Find("BtnRelay"));
            yield return null;
            Check(!Run && All<MainHudFormView>().Length == 0 && Pause.StackDepth == 0 &&
                  All<StartFormView>().Length == 1, $"title restored hud={All<MainHudFormView>().Length} pause={Pause.StackDepth}");
            FindAnyObjectByType<StartFormView>().BtnNewGame.onClick.Invoke();
            yield return new WaitUntil(() => FindAnyObjectByType<WeaponTrial>());
            yield return new WaitForSeconds(.3f);
            Check(!Run && All<MainHudFormView>().Length == 1 && Evo.KillPoints == 0, "trial available");
            var trial = FindAnyObjectByType<WeaponTrial>();
            var points = All<SavePoint>().OrderBy(p => p.SavePointIndex).ToArray();
            Check(points.Length == 2, "two legacy terminals");
            foreach (var point in points)
            {
                var body = trial.GetComponent<Rigidbody>();
                body.velocity = Vector3.zero;
                body.position = point.transform.position - Vector3.forward * 2.3f;
                body.rotation = Quaternion.identity;
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.3f);
                yield return Press(Key.F);
                Check(Pause.StackDepth == 1 && point.IsUnlocked && GameObject.Find("Travel"), "legacy terminal F " + point.SavePointIndex);
                if (point == points[0]) yield return Press(Key.Escape);
            }
            Click("Travel");
            Click("Travel1");
            yield return new WaitForSecondsRealtime(.2f);
            Check(Pause.StackDepth == 0 && All<WeaponTrial>().Single() == trial &&
                (trial.transform.position - points[0].transform.position).magnitude < 2, "legacy teleport retains trial");
            yield return Press(Key.Escape);
            Check(Pause.StackDepth == 1 && GameObject.Find("Title"), "trial pause");
            Click("Title");
            yield return new WaitUntil(() => GameObject.Find("BtnQuit"));
            Check(Pause.StackDepth == 0 && !FindAnyObjectByType<WeaponTrial>(), "trial to title");
            Debug.Log("[Smoke] PASS");
            GameObject.Find("BtnQuit").GetComponent<Button>().onClick.Invoke();
        }
    }
}
#endif
