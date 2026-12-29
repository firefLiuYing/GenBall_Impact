using System.Threading.Tasks;
using GenBall.Map;
using GenBall.Procedure;
using GenBall.Procedure.Execute;
using GenBall.Procedure.Game;
using Yueyn.Main;
using Yueyn.UI;

namespace GenBall.UI
{
    public class StartFormLogic : BusinessFormLogic
    {
        // ### GENERATED_BINDINGS_START ###
        public override string PrefabPath =>
            "Assets/AssetBundles/UI/StartForm/StartForm.prefab";

        public override UIFormType FormType => UIFormType.Popup;

        public StartFormView View { get; private set; }

        // ### GENERATED_BINDINGS_END ###

        private readonly StartFormViewData _viewData = new();

        protected override void OnFormBound(UIFormScript form)
        {
            base.OnFormBound(form);
            View = form.GetComponentInChildren<StartFormView>();

            // 订阅 UI 事件（View 按钮点击 → UIEventBus → Logic）
            Yueyn.UI.UIManager.Instance.UIEventRouter.Subscribe((int)UIEventKey.StartForm_NewGame, OnNewGame);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Subscribe((int)UIEventKey.StartForm_Relay, OnRelay);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Subscribe((int)UIEventKey.StartForm_Continue, OnContinue);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Subscribe((int)UIEventKey.StartForm_LoadGame, OnLoadGame);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Subscribe((int)UIEventKey.StartForm_CloseRequest, OnCloseRequest);

            View.BindRoutes(LoadRelay, StartSunrise);
            _ = RefreshCanContinue();
        }

        protected override void OnFormUnbound(UIFormScript form)
        {
            // 取消 UI 事件订阅
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe((int)UIEventKey.StartForm_NewGame, OnNewGame);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe((int)UIEventKey.StartForm_Relay, OnRelay);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe((int)UIEventKey.StartForm_Continue, OnContinue);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe((int)UIEventKey.StartForm_LoadGame, OnLoadGame);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe((int)UIEventKey.StartForm_CloseRequest, OnCloseRequest);

            View = null;
            base.OnFormUnbound(form);
        }

        protected override void OnFormDestroying()
        {
            // 兜底取消订阅
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe((int)UIEventKey.StartForm_NewGame, OnNewGame);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe((int)UIEventKey.StartForm_Relay, OnRelay);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe((int)UIEventKey.StartForm_Continue, OnContinue);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe((int)UIEventKey.StartForm_LoadGame, OnLoadGame);
            Yueyn.UI.UIManager.Instance.UIEventRouter.Unsubscribe((int)UIEventKey.StartForm_CloseRequest, OnCloseRequest);
            base.OnFormDestroying();
        }

        public static StartFormLogic Open()
        {
            return BusinessLogicManager.Instance.CreateLogic<StartFormLogic>();
        }

        private void OnNewGame() => StartGame(GameStartType.NewGame);
        private void OnRelay() => StartGame(GameStartType.Relay);
        private void OnContinue() => StartGame(GameStartType.Continue);

        private bool _starting;

        private void StartSunrise()
        {
            var route = RelayRoute.Sunrise;
            if (route) StartGame(GameStartType.Relay, RelayCheckpoint.Start(route));
        }

        private string LoadRelay(bool sunrise, bool start)
        {
            if ((SystemRepository.Instance.GetSystem<IGameManagerSystem>().Mode & RunningMode.LoadData) == 0)
                return "已禁用演练读档";
            var route = sunrise ? RelayRoute.Sunrise : null;
            if (sunrise && !route) return "假日出配置缺失";
            if (!RelaySaveStore.For(route).TryLoad(out var checkpoint, out var error)) return error;
            if (start) StartGame(GameStartType.Relay, checkpoint);
            return null;
        }

        private async void StartGame(GameStartType type, RelayCheckpoint checkpoint = default)
        {
            if (_starting) return;
            _starting = true;
            var gameStartSystem = SystemRepository.Instance.GetSystem<IGameStartSystem>();
            var context = await gameStartSystem.PrepareStartAsync(
                new GameStartRequest { Type = type, Checkpoint = checkpoint });

            if (!View) return;
            var launchSystem = SystemRepository.Instance.GetSystem<ILaunchSystem>();
            launchSystem.StartGameWithContext(context);
        }

        private void OnLoadGame()
        {
            if (_starting) return;
            CloseForm();
            SaveSlotFormLogic.Open(saveIndex =>
            {
                _ = StartLoadGame(saveIndex);
            });
        }

        private async Task StartLoadGame(int saveIndex)
        {
            var gameStartSystem = SystemRepository.Instance.GetSystem<IGameStartSystem>();
            var context = await gameStartSystem.PrepareStartAsync(
                new GameStartRequest { Type = GameStartType.LoadGame, SaveIndex = saveIndex });

            var launchSystem = SystemRepository.Instance.GetSystem<ILaunchSystem>();
            launchSystem.StartGameWithContext(context);
        }

        private async Task RefreshCanContinue()
        {
            var saveService = SystemRepository.Instance.GetSystem<ISaveService>();
            if (saveService == null) return;

            var slots = await saveService.GetSaveSlotDatas();
            bool canContinue = false;
            foreach (var slot in slots)
            {
                if (!slot.isEmpty) { canContinue = true; break; }
            }

            _viewData.CanContinue = canContinue;
            View?.SetViewData(_viewData);
        }

        private void OnCloseRequest()
        {
            CloseForm();
        }
    }
}
