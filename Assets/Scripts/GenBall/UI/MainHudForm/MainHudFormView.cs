using GenBall.BattleSystem.AbilityWeapon;
using GenBall.BattleSystem.Framework;
using GenBall.BattleSystem.Weapons.Accessory;
using GenBall.Player;
using Yueyn.Main;
using GenBall.Utils.CodeGenerator.UI;
using UnityEngine;
using UnityEngine.UI;
using Yueyn.UI;

namespace GenBall.UI
{
    public class MainHudFormView : UIBusinessFormBase<MainHudFormViewData>
    {
        // ### GENERATED_BINDINGS_START ###
        private UiViewBinding _binding;

        public Text TxtKillPoints { get; private set; }
        public Text TxtLevel { get; private set; }
        public Text TxtArmor { get; private set; }
        public Text TxtHealth { get; private set; }
        public Text TxtAmmo { get; private set; }
        public Image ImgAim { get; private set; }

        private void BindControls()
        {
            _binding = GetComponent<UiViewBinding>();
            TxtKillPoints = _binding.GetBinding<Text>("TxtKillPoints");
            TxtLevel      = _binding.GetBinding<Text>("TxtLevel");
            TxtArmor      = _binding.GetBinding<Text>("TxtArmor");
            TxtHealth     = _binding.GetBinding<Text>("TxtHealth");
            TxtAmmo       = _binding.GetBinding<Text>("TxtAmmo");
            ImgAim        = _binding.GetBinding<Image>("ImgAim");
        }

        // ### GENERATED_BINDINGS_END ###

        private Text _systems;
        private float _refreshAt;

        private Text _hit, _damage;
        private float _hitUntil, _damageUntil, _breakUntil;

        private float _killUntil;

        public void ShowHit(bool lethal, bool periodic = false)
        {
            if (!lethal && Time.time < _killUntil) return;
            _hitUntil = Time.time + (lethal ? .36f : periodic ? .26f : .15f);
            if (lethal) _killUntil = _hitUntil;
            _hit.text = periodic ? (lethal ? "灼烧击破" : "灼烧") : lethal ? "击破" : "命中";
            _hit.color = lethal ? new Color(1, .78f, .26f) : periodic ? new Color(1, .56f, .3f) : Color.white;
        }

        public void ShowDamage(bool armor, bool broken)
        {
            if (broken) _breakUntil = Time.time + .8f;
            _damageUntil = Mathf.Max(_breakUntil, Time.time + .4f);
            _damage.text = _breakUntil > Time.time ? "护甲破裂" : armor ? "护甲受损" : "受击";
            _damage.color = armor && !broken ? Color.cyan : new Color(1, .38f, .23f);
        }

        private Text Feedback(string id, float offset)
        {
            var label = Instantiate(TxtLevel, TxtLevel.transform.parent);
            label.name = id;
            label.text = "";
            label.alignment = TextAnchor.MiddleCenter;
            label.fontSize = 27;
            label.raycastTarget = false;
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.up * offset;
            rect.sizeDelta = new Vector2(300, 50);
            return label;
        }

        private void LateUpdate()
        {
            if (_hit) _hit.enabled = Time.time < _hitUntil;
            if (_damage) _damage.enabled = Time.time < _damageUntil;
            if (!_systems || Time.unscaledTime < _refreshAt) return;
            _refreshAt = Time.unscaledTime + .1f;
            var player = SystemRepository.Instance.GetSystem<IPlayerSystem>()?.Player;
            if (!player) return;
            var entity = player.GetComponent<BattleEntity>();
            var modules = entity.Get<WeaponLoadout>();
            var ability = entity.Get<PlayerDecisionLayer>()?.Abilities;
            if (ability == null || modules == null) return;
            string Slot(string key, AbilityWeaponId id)
            {
                var cd = ability.GetCooldownRemaining(id);
                var name = ability.GetWeaponConfig(id).DisplayName;
                return cd > 0 ? $"{name} {cd:F1}s" : $"[{key}] {name}";
            }
            var text = entity.Get<GenBall.Enemy.PlayerRestraint>()?.Held == true ? "被吞噬    即将喷出" :
                ability.IsAnyActive ? ability.AbilityHint : ability.IsSwitching ? "切换武器中" :
                $"{Slot("Tab", AbilityWeaponId.StackGun)}    {Slot("2", AbilityWeaponId.Grapple)}    {Slot("3", AbilityWeaponId.Path)}";
            if (modules.Has(GunModule.Choke) && ViewData?.WeaponLevel == 2) text += "    收束";
            if (modules.Has(GunModule.QuickReload)) text += "    快换";
            if (modules.Has(GunModule.Incendiary)) text += "    燃烧弹";
            if (modules.Has(GunModule.ShieldAmp)) text += modules.Amplified ? "    满甲增伤" : "    增伤失效";
            if (modules.Has(GunModule.Overdrive)) text += $"    超频 {modules.Stacks}/{WeaponLoadout.MaxStacks}  {modules.Remaining:F1} 秒";
            _systems.text = text;
            _systems.color = ability.IsAnyActive ? new Color(1, .83f, .32f) : new Color(.7f, .95f, 1);
            bool standardGun = !ability.IsAnyActive && !ability.IsSwitching;
            TxtLevel.gameObject.SetActive(standardGun);
            TxtKillPoints.gameObject.SetActive(standardGun && ImgAim.gameObject.activeSelf);
            TxtAmmo.gameObject.SetActive(standardGun && ImgAim.gameObject.activeSelf);
        }

        private Text _trialLabel;
        private Image _trialBar;

        public void ShowTrialStatus(string message, bool result)
        {
            if (result) _hitUntil = _damageUntil = _breakUntil = 0;
            ImgAim.gameObject.SetActive(!result);
            TxtKillPoints.gameObject.SetActive(!result);
            TxtAmmo.gameObject.SetActive(!result);
            if (!_trialBar && !string.IsNullOrEmpty(message))
            {
                _trialBar = new GameObject("TrialStatus", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var rect = _trialBar.rectTransform;
                rect.SetParent(TxtLevel.transform.parent, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -38f);
                _trialBar.raycastTarget = false;
                _trialBar.color = new Color(.025f, .075f, .12f, .82f);
                _trialLabel = Instantiate(TxtLevel, rect);
                _trialLabel.name = "TxtTrial";
                var labelRect = _trialLabel.rectTransform;
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
                _trialLabel.alignment = TextAnchor.MiddleCenter;
                _trialLabel.fontSize = 27;
                _trialLabel.color = new Color(.74f, .97f, 1f);
                _trialLabel.raycastTarget = false;
            }
            if (!_trialBar) return;
            var bar = _trialBar.rectTransform;
            bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(.5f, result ? .5f : 1f);
            bar.anchoredPosition = result ? Vector2.zero : new Vector2(0f, -38f);
            _trialBar.gameObject.SetActive(!string.IsNullOrEmpty(message));
            _trialLabel.fontSize = result ? 38 : 27;
            _trialLabel.text = message;
            bar.sizeDelta = new Vector2(_trialLabel.preferredWidth + 64f,
                message.Contains("\n") ? (result ? 168f : 100f) : result ? 110f : 62f);
        }

        protected override void DoBusinessStart()
        {
            base.DoBusinessStart();
            BindControls();
            foreach (var label in new Graphic[] { TxtLevel, TxtKillPoints, TxtAmmo, TxtHealth, TxtArmor, ImgAim })
            {
                if (!label) continue;
                var shadow = label.gameObject.GetComponent<Outline>() ?? label.gameObject.AddComponent<Outline>();
                shadow.effectColor = new Color(0.02f, 0.05f, 0.09f, 0.9f);
                shadow.effectDistance = new Vector2(1.5f, -1.5f);
            }
            _hit = Feedback("Hit", 72);
            _damage = Feedback("Damage", -98);
            _systems = Instantiate(TxtLevel, TxtLevel.transform.parent);
            _systems.name = "AbilityStatus";
            var rect = _systems.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(46, 42);
            rect.sizeDelta = new Vector2(1240, 48);
            _systems.alignment = TextAnchor.MiddleLeft;
            _systems.fontSize = 25;
            _systems.raycastTarget = false;
            _systems.text = "";
            if (ImgAim)
            {
                var dot = new GameObject("Center", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                dot.rectTransform.SetParent(ImgAim.rectTransform, false);
                dot.rectTransform.sizeDelta = new Vector2(6f, 6f);
                dot.raycastTarget = false;
                dot.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);
            }
        }

        protected override void RefreshView()
        {
            if (ViewData == null) return;

            if (TxtLevel != null) TxtLevel.text = $"阶段 {ViewData.WeaponLevel}    {ViewData.WeaponName}";
            if (TxtKillPoints != null)
            {
                bool complete = string.IsNullOrEmpty(ViewData.NextWeaponName);
                bool ready = !complete && ViewData.KillPoints >= ViewData.NextThreshold;
                TxtKillPoints.color = ready ? new Color(1f, 0.83f, 0.32f) : new Color(0.6f, 0.97f, 1f);
                TxtKillPoints.text = complete ? "已达最高阶段" : ready
                    ? $"[Q] 进化为{ViewData.NextWeaponName}"
                    : $"进化点   {ViewData.KillPoints} / {ViewData.NextThreshold}";
            }
            if (TxtHealth != null) TxtHealth.text = $"HP: {ViewData.Health}/{ViewData.MaxHealth}";
            if (TxtArmor != null) TxtArmor.text = $"护甲: {ViewData.Armor}/{ViewData.MaxArmor}";
            if (TxtAmmo != null) TxtAmmo.text = ViewData.Reloading ? "换弹中" :
                ViewData.AmmoCount == 0 ? "[R] 换弹" : $"{ViewData.AmmoCount} / {ViewData.AmmoCapacity}";
        }
    }
}
