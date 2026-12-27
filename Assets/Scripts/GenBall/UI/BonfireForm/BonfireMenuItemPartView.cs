using UnityEngine;
using UnityEngine.UI;
using Yueyn.UI;

namespace GenBall.UI
{
    public class BonfireMenuItemPartView : PartViewBase
    {
        // ### GENERATED_BINDINGS_START ###
        public Button Btn { get; private set; }
        public Text TxtLabel { get; private set; }
        public Image ImgIcon { get; private set; }
        // ### GENERATED_BINDINGS_END ###

        protected override void DoBusinessStart()
        {
            base.DoBusinessStart();
            // Manual bindings until code-generator populates GENERATED_BINDINGS above
            if (Btn == null) Btn = transform.Find("Btn")?.GetComponent<Button>();
            if (TxtLabel == null) TxtLabel = transform.Find("TxtLabel")?.GetComponent<Text>();
            if (ImgIcon == null) ImgIcon = transform.Find("ImgIcon")?.GetComponent<Image>();
        }
    }
}
