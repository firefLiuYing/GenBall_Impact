using Yueyn.UI;

namespace GenBall.UI
{
    public class BonfireMenuItemPartLogic : BusinessPartLogic<BonfireMenuItemPartView>,
                                             ICellViewDataReceiver
    {
        // ### GENERATED_BINDINGS_START ###
        public override string PrefabPath =>
            "Assets/AssetBundles/UI/BonfireForm/BonfireMenuItem.prefab";
        // ### GENERATED_BINDINGS_END ###

        private BonfireMenuItemData _data;

        void ICellViewDataReceiver.ReceiveData(int index, object data)
        {
            _data = data as BonfireMenuItemData;
            if (_data == null || BoundView == null) return;

            BoundView.TxtLabel.text = _data.Label;
            BoundView.Btn.interactable = _data.IsEnabled;
            // Grey-out visual: set text color alpha
            var txtColor = BoundView.TxtLabel.color;
            txtColor.a = _data.IsEnabled ? 1f : 0.4f;
            BoundView.TxtLabel.color = txtColor;
        }

        protected override void OnViewBound(PartViewBase view)
        {
            base.OnViewBound(view);
            if (BoundView?.Btn != null)
                BoundView.Btn.onClick.AddListener(OnBtnClick);
        }

        protected override void OnViewUnbound(PartViewBase view)
        {
            if (BoundView?.Btn != null)
                BoundView.Btn.onClick.RemoveListener(OnBtnClick);
            base.OnViewUnbound(view);
        }

        private void OnBtnClick()
        {
            if (_data == null) return;
            Yueyn.UI.UIManager.Instance.UIEventRouter.FireNow(
                (int)UIEventKey.BonfireForm_ItemClicked, _data.Action);
        }
    }
}
