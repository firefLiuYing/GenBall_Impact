using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using Yueyn.UI;

namespace GenBall.UI
{
    public class BonfireFormView : UIBusinessFormBase<BonfireFormViewData>
    {
        // ### GENERATED_BINDINGS_START ###
        public RectTransform MenuListContainer { get; private set; }
        public Text TxtTitle { get; private set; }
        public Text TxtHint { get; private set; }
        // ### GENERATED_BINDINGS_END ###

        public CanvasGroup CanvasGroup { get; private set; }

        // ===== Canvas placement (relative to save point, configurable in prefab Inspector) =====

        [SerializeField]
        [Tooltip("Canvas 占视口的比例（0-1）")]
        private float _canvasFillRatio = 0.85f;

        [SerializeField]
        [Tooltip("Canvas 距存档点的水平偏移（米），小值=贴近投影仪")]
        private float _canvasOffsetHorizontal = 0.3f;

        [SerializeField]
        [Tooltip("Canvas 距存档点的竖直偏移（米）")]
        private float _canvasOffsetVertical = 0f;

        [SerializeField]
        [Tooltip("Canvas 俯仰倾角（度），正值微仰")]
        private float _canvasTiltPitch = 5f;

        [SerializeField]
        [Tooltip("Canvas 水平倾角（度），正值偏右")]
        private float _canvasTiltYaw = 3f;

        public float CanvasFillRatio => _canvasFillRatio;
        public float CanvasOffsetHorizontal => _canvasOffsetHorizontal;
        public float CanvasOffsetVertical => _canvasOffsetVertical;
        public float CanvasTiltPitch => _canvasTiltPitch;
        public float CanvasTiltYaw => _canvasTiltYaw;

        protected override void DoBusinessStart()
        {
            base.DoBusinessStart();
            // Manual bindings until code-generator populates GENERATED_BINDINGS above
            if (MenuListContainer == null) MenuListContainer = transform.Find("MenuListContainer")?.GetComponent<RectTransform>();
            if (TxtTitle == null) TxtTitle = transform.Find("TxtTitle")?.GetComponent<Text>();
            if (TxtHint == null) TxtHint = transform.Find("TxtHint")?.GetComponent<Text>();

            // Ensure CanvasGroup exists for fade animations
            CanvasGroup = GetComponent<CanvasGroup>();
            if (CanvasGroup == null)
                CanvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Yueyn.UI.UIManager.Instance.UIEventRouter.FireNow(
                    (int)UIEventKey.BonfireForm_CloseRequested);
            }

            if (Input.GetKeyDown(KeyCode.UpArrow))
            {
                Yueyn.UI.UIManager.Instance.UIEventRouter.FireNow(
                    (int)UIEventKey.BonfireForm_NavigateUp);
            }

            if (Input.GetKeyDown(KeyCode.DownArrow))
            {
                Yueyn.UI.UIManager.Instance.UIEventRouter.FireNow(
                    (int)UIEventKey.BonfireForm_NavigateDown);
            }

            if (Input.GetKeyDown(KeyCode.Return))
            {
                Yueyn.UI.UIManager.Instance.UIEventRouter.FireNow(
                    (int)UIEventKey.BonfireForm_Confirm);
            }
        }
    }
}
