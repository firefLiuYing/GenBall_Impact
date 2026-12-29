using Yueyn.UI;

namespace GenBall.UI
{
    public class BonfireFormLogic : BusinessFormLogic
    {
        public override string PrefabPath => "Assets/AssetBundles/UI/BonfireForm/BonfireForm.prefab";
        public override UIFormType FormType => UIFormType.Popup;
        protected override bool CloseImmediately => true;
        public BonfireFormView View { get; private set; }

        public static BonfireFormLogic Open() =>
            BusinessLogicManager.Instance.CreateLogic<BonfireFormLogic>();

        protected override void OnFormCreated()
        {
            if (BoundForm) View = BoundForm.GetComponentInChildren<BonfireFormView>();
        }

        protected override void OnFormUnbound(UIFormScript form) => View = null;
    }
}
