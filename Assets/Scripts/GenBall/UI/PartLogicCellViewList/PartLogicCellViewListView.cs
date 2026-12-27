using GenBall.Utils.CodeGenerator.UI;
using UnityEngine;
using UnityEngine.UI;
using Yueyn.UI;

namespace GenBall.UI
{
    public class PartLogicCellViewListView : PartViewBase<PartLogicCellViewListViewData>
    {
        // ### GENERATED_BINDINGS_START ###
        private UiViewBinding _binding;

        public ScrollRect ScrollView { get; private set; }

        private void BindControls()
        {
            _binding = GetComponent<UiViewBinding>();
            ScrollView = _binding.GetBinding<ScrollRect>("ScrollView");
        }

        // ### GENERATED_BINDINGS_END ###

        protected override void DoBusinessStart()
        {
            base.DoBusinessStart();
            BindControls();
        }

        protected override void RefreshView()
        {
            // TODO: 在此处实现 View 刷新逻辑
        }
    }
}

