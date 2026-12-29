using GenBall.Utils.CodeGenerator.UI;
using UnityEngine;
using UnityEngine.UI;
using Yueyn.UI;

namespace GenBall.UI
{
    public class StartFormView : UIBusinessFormBase<StartFormViewData>
    {
        // ### GENERATED_BINDINGS_START ###
        private UiViewBinding _binding;

        public Text TxtTitle { get; private set; }
        public Button BtnNewGame { get; private set; }
        public Button BtnContinue { get; private set; }
        public Button BtnLoadGame { get; private set; }

        private void BindControls()
        {
            _binding = GetComponent<UiViewBinding>();
            TxtTitle    = _binding.GetBinding<Text>("TxtTitle");
            BtnNewGame  = _binding.GetBinding<Button>("BtnNewGame");
            BtnContinue = _binding.GetBinding<Button>("BtnContinue");
            BtnLoadGame = _binding.GetBinding<Button>("BtnLoadGame");
        }

        // ### GENERATED_BINDINGS_END ###

        private Button _relayContinue, _sunriseContinue;
        private System.Func<bool, bool, string> _loadRelay;
        private System.Action _startSunrise;

        public void BindRoutes(System.Func<bool, bool, string> loadRelay, System.Action startSunrise)
        {
            _loadRelay = loadRelay;
            _startSunrise = startSunrise;
            RefreshContinue(false);
        }

        private void RefreshContinue(bool start, bool sunrise = false)
        {
            if (_loadRelay == null || !_relayContinue || !_sunriseContinue) return;
            if (!start)
            {
                RefreshButton(_relayContinue, false, false);
                RefreshButton(_sunriseContinue, true, false);
            }
            else RefreshButton(sunrise ? _sunriseContinue : _relayContinue, sunrise, true);
        }

        private void RefreshButton(Button button, bool sunrise, bool start)
        {
            var error = _loadRelay(sunrise, start);
            button.interactable = error == null;
            button.GetComponentInChildren<Text>().text = error ?? (sunrise ? "继续假日出" : "继续双区演练");
        }

        private Button AddButton(string id, string label, UnityEngine.Events.UnityAction action)
        {
            var button = Instantiate(BtnNewGame, BtnNewGame.transform.parent);
            button.name = id;
            button.GetComponentInChildren<Text>().text = label;
            button.onClick.AddListener(action);
            return button;
        }

        protected override void DoBusinessStart()
        {
            base.DoBusinessStart();
            BindControls();
            var sunrise = AddButton("BtnSunrise", "假日出", () => _startSunrise?.Invoke());
            _sunriseContinue = AddButton("BtnSunriseContinue", "继续假日出", () => RefreshContinue(true, true));
            var relay = AddButton("BtnRelay", "双区演练", () =>
                Yueyn.UI.UIManager.Instance.UIEventRouter.FireNow((int)UIEventKey.StartForm_Relay));
            _relayContinue = AddButton("BtnRelayContinue", "继续双区演练", () => RefreshContinue(true));
            var quit = AddButton("BtnQuit", "退出游戏", FieldMenu.Quit);
            RefreshContinue(false);
            BtnContinue.GetComponentInChildren<Text>().text = "继续旧存档";
            BtnLoadGame.GetComponentInChildren<Text>().text = "读取旧存档";
            var buttons = new[] { sunrise, _sunriseContinue, relay, _relayContinue, BtnNewGame, BtnContinue, BtnLoadGame, quit };
            for (int i = 0; i < buttons.Length; i++)
            {
                var rect = (RectTransform)buttons[i].transform;
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, 54);
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 39 - 62 * i);
            }
            BindButtonEvents();
        }

        /// <summary>
        /// 按钮绑定 UI 事件（View → UIEventBus → Logic）
        /// </summary>
        private void BindButtonEvents()
        {
            if (BtnNewGame != null)
                BtnNewGame.onClick.AddListener(() =>
                    Yueyn.UI.UIManager.Instance.UIEventRouter.FireNow((int)UIEventKey.StartForm_NewGame));

            if (BtnContinue != null)
                BtnContinue.onClick.AddListener(() =>
                    Yueyn.UI.UIManager.Instance.UIEventRouter.FireNow((int)UIEventKey.StartForm_Continue));

            if (BtnLoadGame != null)
                BtnLoadGame.onClick.AddListener(() =>
                    Yueyn.UI.UIManager.Instance.UIEventRouter.FireNow((int)UIEventKey.StartForm_LoadGame));
        }

        protected override void RefreshView()
        {
            if (ViewData == null) return;
            BtnContinue.interactable = ViewData.CanContinue;
        }
    }
}
