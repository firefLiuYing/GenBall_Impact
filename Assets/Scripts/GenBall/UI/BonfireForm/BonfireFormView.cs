using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Yueyn.UI;

namespace GenBall.UI
{
    // Screen-space projection shared by the station and interruption menus.
    public class BonfireFormView : UIBusinessFormBase<BonfireFormViewData>
    {
        private static readonly Color Cyan = new(.38f, .95f, 1);
        private static readonly Color Muted = new(.65f, .81f, .86f);
        private static readonly Color Ink = new(.025f, .09f, .14f, .97f);
        private static readonly Color Idle = new(.065f, .18f, .24f);
        private readonly List<Button> _rows = new();
        private RectTransform _panel;
        private Text _heading, _detail, _footer;
        private int _selected;
        private int _count;

        protected override void DoBusinessStart()
        {
            base.DoBusinessStart();
            var bg = transform.Find("ImgBg").GetComponent<Image>();
            bg.color = new Color(.01f, .035f, .06f, .76f);
            bg.sprite = null;
            bg.rectTransform.anchorMin = Vector2.zero;
            bg.rectTransform.anchorMax = Vector2.one;
            bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;
            _panel = (RectTransform)transform.Find("MenuListContainer");
            _panel.SetAsLastSibling();
            Place(_panel, 0, 0, 960, 704);
            _panel.gameObject.AddComponent<Image>().color = Ink;
            Bar("Signal", -374, 350, 212, 5, Cyan);
            Bar("Horizon", 106, 350, 748, 2, Idle);
            Bar("Divider", 0, 170, 864, 2, Idle);
            _heading = transform.Find("TxtTitle").GetComponent<Text>();
            _detail = transform.Find("TxtHint").GetComponent<Text>();
            Setup(_heading, _panel, 0, 261, 864, 70, 46, Color.white);
            Setup(_detail, _panel, 0, 202, 864, 52, 26, Muted);
            Label(_panel, "Channel", "GENBALL     /     FIELD  LINK", 0, 310, 864, 32, 19, Cyan);
            _footer = Label(_panel, "Controls", "", 0, -300, 864, 44, 23, Muted);
            Resize();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_panel) Resize();
        }

        private void Resize()
        {
            var size = ((RectTransform)transform).rect.size;
            _panel.localScale = Vector3.one * Mathf.Min(1, size.x / 1020, size.y / 760);
        }

        private static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
        }

        private Image Bar(string id, float x, float y, float w, float h, Color color)
        {
            var go = new GameObject(id, typeof(RectTransform), typeof(Image)) { layer = gameObject.layer };
            var image = go.GetComponent<Image>();
            image.transform.SetParent(_panel, false);
            Place(image.rectTransform, x, y, w, h);
            image.color = color;
            return image;
        }

        private Text Label(Transform parent, string id, string value, float x, float y,
            float w, float h, int size, Color color)
        {
            var label = Instantiate(_heading, parent);
            label.name = id;
            Setup(label, parent, x, y, w, h, size, color);
            label.text = value;
            return label;
        }

        private static void Setup(Text label, Transform parent, float x, float y,
            float w, float h, int size, Color color)
        {
            label.transform.SetParent(parent, false);
            Place(label.rectTransform, x, y, w, h);
            label.fontSize = size;
            label.color = color;
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = size;
            label.raycastTarget = false;
            label.alignment = TextAnchor.MiddleLeft;
        }

        public void Page(string title, string detail, string footer)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            _heading.text = title;
            _detail.text = detail;
            _footer.text = footer;
            _count = _selected = 0;
            foreach (var row in _rows) row.gameObject.SetActive(false);
        }

        public void Add(string id, string text, string hint, Action action)
        {
            int index = _count++;
            if (_rows.Count <= index)
            {
                var image = Bar(id, 0, 120 - index * 70, 864, 62, Idle);
                var button = image.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.transition = Selectable.Transition.None;
                var trigger = image.gameObject.AddComponent<EventTrigger>();
                var hover = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                hover.callback.AddListener(_ => Select(index));
                trigger.triggers.Add(hover);
                Label(image.transform, "Action", "", -233, 0, 338, 64, 30, Color.white);
                Label(image.transform, "Hint", "", 165, 0, 474, 64, 24, Muted).alignment = TextAnchor.MiddleRight;
                _rows.Add(button);
            }

            var row = _rows[index];
            if (_count >= 7)
            {
                float spacing = 420f / _count;
                for (int i = 0; i < _count; i++)
                    Place((RectTransform)_rows[i].transform, 0, 154 - (i + .5f) * spacing, 864, spacing - 6);
            }
            else
                Place((RectTransform)row.transform, 0, 120 - index * 70, 864, 62);
            row.name = id;
            row.transform.GetChild(0).GetComponent<Text>().text = text;
            row.transform.GetChild(1).GetComponent<Text>().text = hint;
            row.onClick.RemoveAllListeners();
            row.onClick.AddListener(() => action());
            row.gameObject.SetActive(true);
            Select(_selected);
        }

        private void Select(int index)
        {
            _selected = index;
            for (int i = 0; i < _count; i++)
            {
                bool active = i == index;
                var row = _rows[i];
                row.image.color = active ? Cyan : Idle;
                row.transform.GetChild(0).GetComponent<Text>().color = active ? Ink : Color.white;
                row.transform.GetChild(1).GetComponent<Text>().color = active ? Ink : Muted;
            }
        }

        public void Move(int delta)
        {
            if (_count > 0) Select((_selected + delta + _count) % _count);
        }

        public void Confirm()
        {
            if (_count > 0) _rows[_selected].onClick.Invoke();
        }
    }
}
