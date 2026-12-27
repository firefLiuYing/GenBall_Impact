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

        private Text _trialLabel;
        private Image _trialBar;

        public void ShowTrialStatus(string message, bool result)
        {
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
            bar.sizeDelta = new Vector2(_trialLabel.preferredWidth + 64f, result ? 110f : 62f);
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
            if (TxtArmor != null) TxtArmor.text = $"护甲: {ViewData.Armor}/{ViewData.MaxHealth}";
            if (TxtAmmo != null) TxtAmmo.text = ViewData.Reloading ? "换弹中" :
                ViewData.AmmoCount == 0 ? "[R] 换弹" : $"{ViewData.AmmoCount} / {ViewData.AmmoCapacity}";
        }
    }
}
