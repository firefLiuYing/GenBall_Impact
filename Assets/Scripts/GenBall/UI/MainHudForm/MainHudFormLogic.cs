using GenBall.BattleSystem.Weapons.Components.Ammo;
using GenBall.Event;
using GenBall.BattleSystem.Weapons.Accessory;
using Yueyn.Main;
using Yueyn.Event;
using Yueyn.UI;

namespace GenBall.UI
{
    public class MainHudFormLogic : BusinessFormLogic
    {
        // ### GENERATED_BINDINGS_START ###
        public override string PrefabPath =>
            "Assets/AssetBundles/UI/MainHudForm/MainHudForm.prefab";

        public override UIFormType FormType => UIFormType.Persistent;

        public MainHudFormView View { get; private set; }

        // ### GENERATED_BINDINGS_END ###

        private readonly MainHudFormViewData _viewData = new();
        protected override bool CloseImmediately => true;

        protected override void OnFormCreated()
        {
            base.OnFormCreated();
            View = BoundForm.GetComponentInChildren<MainHudFormView>();
        }

        protected override void OnFormBound(UIFormScript form)
        {
            base.OnFormBound(form);

            CEventRouter.Instance.Subscribe<bool, bool>((int)GlobalEventId.EnemyHit, OnEnemyHit);
            CEventRouter.Instance.Subscribe<string, bool>((int)GlobalEventId.TrialStatusChanged, OnTrialStatusChanged);
            CEventRouter.Instance.Subscribe<int>((int)GlobalEventId.HealthChanged, OnHealthChanged);
            CEventRouter.Instance.Subscribe<int>((int)GlobalEventId.ArmorChanged, OnArmorChanged);
            CEventRouter.Instance.Subscribe<int>((int)GlobalEventId.MaxArmorChanged, OnMaxArmorChanged);
            CEventRouter.Instance.Subscribe<int>((int)GlobalEventId.MaxHealthChanged, OnMaxHealthChanged);
            CEventRouter.Instance.Subscribe<int>((int)GlobalEventId.KillPointsChanged, OnKillPointsChanged);
            CEventRouter.Instance.Subscribe<int>((int)GlobalEventId.LevelChanged, OnWeaponLevelChanged);
            CEventRouter.Instance.Subscribe<AmmoDisplayInfo>((int)GlobalEventId.MagazineInfoChange, OnMagazineInfoChanged);
            var evolution = SystemRepository.Instance.GetSystem<IEvolutionSystem>();
            if (evolution != null)
            {
                _viewData.KillPoints = evolution.KillPoints;
                OnWeaponLevelChanged(evolution.CurrentEvolutionLevel);
            }
        }

        protected override void OnFormUnbound(UIFormScript form)
        {
            CEventRouter.Instance.Unsubscribe<bool, bool>((int)GlobalEventId.EnemyHit, OnEnemyHit);
            CEventRouter.Instance.Unsubscribe<string, bool>((int)GlobalEventId.TrialStatusChanged, OnTrialStatusChanged);
            CEventRouter.Instance.Unsubscribe<int>((int)GlobalEventId.HealthChanged, OnHealthChanged);
            CEventRouter.Instance.Unsubscribe<int>((int)GlobalEventId.ArmorChanged, OnArmorChanged);
            CEventRouter.Instance.Unsubscribe<int>((int)GlobalEventId.MaxArmorChanged, OnMaxArmorChanged);
            CEventRouter.Instance.Unsubscribe<int>((int)GlobalEventId.MaxHealthChanged, OnMaxHealthChanged);
            CEventRouter.Instance.Unsubscribe<int>((int)GlobalEventId.KillPointsChanged, OnKillPointsChanged);
            CEventRouter.Instance.Unsubscribe<int>((int)GlobalEventId.LevelChanged, OnWeaponLevelChanged);
            CEventRouter.Instance.Unsubscribe<AmmoDisplayInfo>((int)GlobalEventId.MagazineInfoChange, OnMagazineInfoChanged);

            View = null;
            base.OnFormUnbound(form);
        }

        protected override void OnFormDestroying()
        {
            CEventRouter.Instance.Unsubscribe<bool, bool>((int)GlobalEventId.EnemyHit, OnEnemyHit);
            CEventRouter.Instance.Unsubscribe<string, bool>((int)GlobalEventId.TrialStatusChanged, OnTrialStatusChanged);
            // 兜底取消订阅
            CEventRouter.Instance.Unsubscribe<int>((int)GlobalEventId.HealthChanged, OnHealthChanged);
            CEventRouter.Instance.Unsubscribe<int>((int)GlobalEventId.ArmorChanged, OnArmorChanged);
            CEventRouter.Instance.Unsubscribe<int>((int)GlobalEventId.MaxArmorChanged, OnMaxArmorChanged);
            CEventRouter.Instance.Unsubscribe<int>((int)GlobalEventId.MaxHealthChanged, OnMaxHealthChanged);
            CEventRouter.Instance.Unsubscribe<int>((int)GlobalEventId.KillPointsChanged, OnKillPointsChanged);
            CEventRouter.Instance.Unsubscribe<int>((int)GlobalEventId.LevelChanged, OnWeaponLevelChanged);
            CEventRouter.Instance.Unsubscribe<AmmoDisplayInfo>((int)GlobalEventId.MagazineInfoChange, OnMagazineInfoChanged);
            base.OnFormDestroying();
        }

        public static MainHudFormLogic Open()
        {
            return BusinessLogicManager.Instance.CreateLogic<MainHudFormLogic>();
        }

        private void OnTrialStatusChanged(string message, bool result)
        {
            // A scene owner can clear its status after Unity has destroyed the HUD on quit.
            if (View && View.ImgAim) View.ShowTrialStatus(message, result);
        }

        private void OnEnemyHit(bool lethal, bool periodic)
        {
            if (View) View.ShowHit(lethal, periodic);
        }

        private void OnHealthChanged(int health)
        {
            if (View && health < _viewData.Health) View.ShowDamage(false, false);
            _viewData.Health = health;
            RefreshDisplay();
        }

        private void OnArmorChanged(int armor)
        {
            if (View && armor < _viewData.Armor) View.ShowDamage(true, armor == 0);
            _viewData.Armor = armor;
            RefreshDisplay();
        }

        private void OnMaxArmorChanged(int maxArmor)
        {
            _viewData.MaxArmor = maxArmor;
            RefreshDisplay();
        }

        private void OnMaxHealthChanged(int maxHealth)
        {
            _viewData.MaxHealth = maxHealth;
            RefreshDisplay();
        }

        private void OnKillPointsChanged(int killPoints)
        {
            _viewData.KillPoints = killPoints;
            RefreshDisplay();
        }

        private void OnWeaponLevelChanged(int level)
        {
            var evolution = SystemRepository.Instance.GetSystem<IEvolutionSystem>();
            _viewData.WeaponLevel = level;
            _viewData.WeaponName = evolution?.CurrentStage?.displayName ?? "手枪";
            _viewData.NextWeaponName = evolution?.NextStage?.displayName;
            _viewData.NextThreshold = evolution?.NextStage?.needKillPoints ?? 0;
            RefreshDisplay();
        }

        private void OnMagazineInfoChanged(AmmoDisplayInfo info)
        {
            _viewData.AmmoCount = info.CurrentValue;
            _viewData.Reloading = info.Type == AmmoDisplayType.Charge;
            _viewData.AmmoCapacity = info.MaxValue;
            RefreshDisplay();
        }

        private void RefreshDisplay()
        {
            View?.SetViewData(_viewData);
        }
    }
}
